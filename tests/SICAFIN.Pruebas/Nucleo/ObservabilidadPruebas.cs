using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Text.RegularExpressions;
using Dapper;
using Microsoft.AspNetCore.Builder;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.EventLog;
using Microsoft.Extensions.Options;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Identidad;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Modulos.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "U-01")]
public sealed partial class ObservabilidadPruebas : BaseDePrueba
{
    private static readonly Guid SesionSistema = Guid.Parse("01920000-0000-7000-8000-000000000001");
    private static readonly Guid ArticuloSemilla = Guid.Parse("534ecbeb-e014-51b1-9947-096c24433e2b");

    [Fact]
    [Trait("Criterio", "U-01/CA-14")]
    public async Task UnidadDeTrabajo_PublicaMetricasDeBeginImmediateIdempotenciaYRechazos()
    {
        var ct = TestContext.Current.CancellationToken;
        SesionDePrueba = SesionSistema;
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            () => SesionDePrueba);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        var espera = 0;
        var ejecucion = 0;
        var repetidos = 0;
        var rechazos = 0;
        var codigosRechazo = new ConcurrentBag<string?>();

        using var listener = new MeterListener
        {
            InstrumentPublished = (instrument, meterListener) =>
            {
                if (instrument.Meter.Name == MetricasPersistencia.NombreMedidor)
                {
                    meterListener.EnableMeasurementEvents(instrument);
                }
            },
        };
        listener.SetMeasurementEventCallback<double>((instrument, _, _, _) =>
        {
            if (instrument.Name == "sicafin.bd.begin_immediate.espera_ms")
            {
                Interlocked.Increment(ref espera);
            }
            else if (instrument.Name == "sicafin.bd.begin_immediate.ejecucion_ms")
            {
                Interlocked.Increment(ref ejecucion);
            }
        });
        listener.SetMeasurementEventCallback<long>((instrument, _, tags, _) =>
        {
            if (instrument.Name == "sicafin.comandos.idempotentes.repetidos")
            {
                Interlocked.Increment(ref repetidos);
            }
            else if (instrument.Name == "sicafin.bd.rechazos")
            {
                Interlocked.Increment(ref rechazos);
                foreach (var tag in tags)
                {
                    if (tag.Key == "codigo")
                    {
                        codigosRechazo.Add(tag.Value as string);
                    }
                }
            }
        });
        listener.Start();

        var uow = new UnidadDeTrabajo(fabrica, new TraductorErroresRespaldo(), TimeProvider.System);
        var comandoId = Guid.CreateVersion7();
        var paramId = Guid.CreateVersion7();

        await using (var tx = await uow.Iniciar(ct))
        {
            await tx.Conexion.ExecuteAsync(
                new CommandDefinition(
                    "INSERT INTO reg_parametro_normativo (parametro_id, articulo_id, codigo, valor, unidad, vigente_desde) VALUES (@id, @art, 'PRUEBA_METRICA', 1, 'DIAS', '2026-01-01');",
                    new { id = paramId, art = ArticuloSemilla },
                    tx.Transaccion,
                    cancellationToken: ct));
            Assert.True((await tx.Confirmar(comandoId, "OpMetrica", "reg_parametro_normativo", paramId.ToString("D"), "ok", ct)).EsExito);
        }

        _ = await uow.YaProcesado(comandoId, ct);

        await using (var txRechazo = await uow.Iniciar(ct))
        {
            // Reutilizar el mismo ComandoId para otra operación produce rechazo funcional auditable.
            var fallo = await txRechazo.Confirmar(comandoId, "OpMetricaDistinta", "reg_parametro_normativo", paramId.ToString("D"), "duplicado", ct);
            Assert.True(fallo.EsFallo);
        }

        Assert.True(espera >= 2);
        Assert.True(ejecucion >= 2);
        Assert.True(repetidos >= 1);
        Assert.True(rechazos >= 1);
        Assert.NotEmpty(codigosRechazo);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-14")]
    public async Task RegistrosDeServicio_NoExponenTokenClaveNiIdentificacionYUsanLoggerMessage()
    {
        var ct = TestContext.Current.CancellationToken;
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            () => SesionDePrueba);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        var proveedor = new ProveedorLogsMemoria();
        using var factory = LoggerFactory.Create(b => b.AddProvider(proveedor));
        var validador = new ValidadorSesion(
            fabrica,
            Options.Create(new OpcionesSeguridad()),
            factory.CreateLogger<ValidadorSesion>());

        const string tokenSecreto = "tokensecreto_0123456789abcdef_no_debe_salir";
        var res = await validador.ValidarToken(tokenSecreto, ct);
        Assert.False(res.EsValida);

        // Ningún mensaje de log contiene tokens, claves ni cédulas.
        Assert.DoesNotContain(proveedor.Mensajes, m => m.Contains(tokenSecreto, StringComparison.Ordinal));

        // El código de SICAFIN.Servicio usa [LoggerMessage] y no llamadas directas logger.Log*.
        var archivosServicio = Directory.EnumerateFiles(RutasRepositorio.Ruta("src", "SICAFIN.Servicio"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(s => s is "bin" or "obj"))
            .Where(f => LlamadaDirectaLog().IsMatch(File.ReadAllText(f)))
            .ToArray();
        Assert.Empty(archivosServicio);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-14")]
    public void HostServicio_RegistraProveedorDeVisorDeEventosEnWindows()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("El visor de eventos solo existe en Windows.");
            return;
        }

        using var app = Program.CrearAplicacion(["--Kestrel:Endpoints:Prueba:Url=http://127.0.0.1:0"]);
        var proveedores = app.Services.GetServices<ILoggerProvider>();

        Assert.Contains(proveedores, p => p is EventLogLoggerProvider);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-14")]
    public void HostServicio_EnDevelopment_NoRegistraProveedorDeVisorDeEventos()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("El visor de eventos solo existe en Windows.");
            return;
        }

        using var app = Program.CrearAplicacion([
            "--environment=Development",
            "--Kestrel:Endpoints:Prueba:Url=http://127.0.0.1:0",
        ]);
        var proveedores = app.Services.GetServices<ILoggerProvider>();

        Assert.DoesNotContain(proveedores, p => p is EventLogLoggerProvider);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-14")]
    public void HostServicio_EmiteTraceIdYSpanIdEnAmbitoDeLogCuandoHayActividadActiva()
    {
        using var app = Program.CrearAplicacion(["--Kestrel:Endpoints:Prueba:Url=http://127.0.0.1:0"]);
        var tracking = app.Services.GetRequiredService<IOptions<LoggerFactoryOptions>>().Value.ActivityTrackingOptions;

        Assert.True(
            tracking.HasFlag(ActivityTrackingOptions.TraceId | ActivityTrackingOptions.SpanId),
            $"Se esperaba TraceId | SpanId activos por defecto en el host, pero se obtuvo: {tracking}");

        if (OperatingSystem.IsWindows())
        {
            Assert.True(typeof(ISupportExternalScope).IsAssignableFrom(typeof(EventLogLoggerProvider)));
        }

        var proveedor = new ProveedorLogsConAmbito();
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args =
            [
                "--Kestrel:Endpoints:Prueba:Url=http://127.0.0.1:0",
                "--Logging:EventLog:LogLevel:Default=None",
            ],
            ContentRootPath = AppContext.BaseDirectory,
        });
        builder.Logging.AddProvider(proveedor);
        _ = ServidorGrpc.Configurar(builder);
        _ = RegistroServicios.Registrar(builder.Services, builder.Configuration);
        using var appConCaptura = builder.Build();

        using var actividad = new Activity("PruebaObservabilidadTraceId").Start();
        Assert.NotNull(Activity.Current);

        var traductor = appConCaptura.Services.GetRequiredService<ITraductorErrores>();
        _ = traductor.Traducir(new InvalidOperationException("Fallo simulado para verificar TraceId y SpanId"));

        var entrada = Assert.Single(proveedor.Registros);
        Assert.Contains(
            entrada.Ambitos,
            p => string.Equals(p.Key, "TraceId", StringComparison.Ordinal)
                 && string.Equals(p.Value?.ToString(), actividad.TraceId.ToString(), StringComparison.Ordinal));
        Assert.Contains(
            entrada.Ambitos,
            p => string.Equals(p.Key, "SpanId", StringComparison.Ordinal)
                 && string.Equals(p.Value?.ToString(), actividad.SpanId.ToString(), StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-14")]
    public void Evento2001_NoEmiteTextoLibreDeLaTrazaNiRutasEnMensajeExcepcionNiCausas()
    {
        var (_, mensaje, excepcion) = TraducirYCapturar(LanzarExcepcionConTrazaSensible());

        var renderizado = string.Join(
            Environment.NewLine,
            mensaje,
            excepcion,
            excepcion.StackTrace,
            excepcion.InnerException?.StackTrace);
        AssertSinDatosSinteticos(renderizado);
        Assert.DoesNotContain(DirectorioDeEstaPrueba(), renderizado, StringComparison.OrdinalIgnoreCase);

        // Se conserva el diagnóstico seguro: tipos y marcos propios, también de la causa interna.
        Assert.Contains(nameof(InvalidOperationException), renderizado, StringComparison.Ordinal);
        Assert.Contains(nameof(ArgumentException), renderizado, StringComparison.Ordinal);
        Assert.Contains(nameof(LanzarExcepcionConTrazaSensible), excepcion.StackTrace, StringComparison.Ordinal);
        Assert.Contains(nameof(LanzarCausaConTrazaSensible), excepcion.InnerException?.StackTrace, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-14")]
    public void Evento2001_NoEmiteMensajesNiDataDeLaExcepcionNiDeSusCausasAgregadas()
    {
        var interna = new ArgumentException(TextoSensible);
        interna.Data[NombreSintetico] = IdentificacionSintetica;
        var agregada = new AggregateException(
            TextoSensible,
            interna,
            new SqliteException($"SQLite Error 1: 'unrecognized token: \"{TextoSensible}\"'.", 1));
        var excepcion = new InvalidOperationException(TextoSensible, agregada);
        excepcion.Data[NombreSintetico] = IdentificacionSintetica;

        var (error, mensaje, registrada) = TraducirYCapturar(excepcion);

        var renderizado = string.Join(Environment.NewLine, mensaje, registrada, registrada.Message);
        AssertSinDatosSinteticos(renderizado);
        Assert.Empty(registrada.Data);
        Assert.Contains(error.Codigo, mensaje, StringComparison.Ordinal);
        Assert.Contains(typeof(InvalidOperationException).FullName!, mensaje, StringComparison.Ordinal);
        Assert.Contains(nameof(AggregateException), renderizado, StringComparison.Ordinal);
        Assert.Contains(nameof(ArgumentException), renderizado, StringComparison.Ordinal);
        Assert.Contains("código de motor 1/1", renderizado, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-14")]
    public void Evento2001_DeRechazoSqliteConservaSoloElCodigoEstableYLosCodigosDelMotor()
    {
        var excepcion = new InvalidOperationException(
            TextoSensible,
            new SqliteException($"SQLite Error 19: 'E-DAT-001: {TextoSensible}'.", 19, 1811));

        var (_, mensaje, registrada) = TraducirYCapturar(excepcion);

        var renderizado = string.Join(Environment.NewLine, mensaje, registrada);
        AssertSinDatosSinteticos(renderizado);
        Assert.Contains("(motor 1811): E-DAT-001.", mensaje, StringComparison.Ordinal);
        Assert.Contains("código de motor 19/1811", renderizado, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-14")]
    public void Evento2001_NoReemplazaElErrorOriginalSiElMensajeDeLaExcepcionFalla()
    {
        var (error, mensaje, registrada) = TraducirYCapturar(new ExcepcionConMensajeQueFalla());

        Assert.Equal("E-DAT-000", error.Codigo);
        Assert.Contains(nameof(ExcepcionConMensajeQueFalla), mensaje, StringComparison.Ordinal);
        Assert.Contains(nameof(ExcepcionConMensajeQueFalla), registrada.ToString(), StringComparison.Ordinal);
    }

    private const string NombreSintetico = "Persona Sintetica";
    private const string IdentificacionSintetica = "17-1234567-8";
    private const string TextoSensible =
        "socio " + NombreSintetico + " cedula " + IdentificacionSintetica + " pasaporte PX-445566 tokensesionsintetico";

    private static (Error Error, string Mensaje, Exception Excepcion) TraducirYCapturar(Exception excepcion)
    {
        var proveedorLogs = new ProveedorLogsConAmbito();
        var servicios = new ServiceCollection();
        servicios.AddLogging(b => b.AddProvider(proveedorLogs));
        new ModuloComun().RegistrarServicios(servicios, new ConfigurationManager());
        using var proveedor = servicios.BuildServiceProvider();

        var error = proveedor.GetRequiredService<ITraductorErrores>().Traducir(excepcion);

        var registro = Assert.Single(proveedorLogs.Registros);
        Assert.NotNull(registro.Excepcion);
        return (error, registro.Mensaje, registro.Excepcion);
    }

    private static void AssertSinDatosSinteticos(string renderizado)
    {
        foreach (var dato in new[] { NombreSintetico, IdentificacionSintetica, "PX-445566", "tokensesionsintetico" })
        {
            Assert.DoesNotContain(dato, renderizado, StringComparison.Ordinal);
        }
    }

    private static string DirectorioDeEstaPrueba([CallerFilePath] string ruta = "") => Path.GetDirectoryName(ruta)!;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static InvalidOperationException LanzarExcepcionConTrazaSensible()
    {
        try
        {
            try
            {
                LanzarCausaConTrazaSensible();
            }
            catch (ArgumentException causa)
            {
                throw new InvalidOperationException("Fallo sintético", causa);
            }
        }
        catch (InvalidOperationException ex)
        {
            return ex;
        }

        throw new UnreachableException();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void LanzarCausaConTrazaSensible()
    {
        var causa = new ArgumentException("Causa sintética");
        ExceptionDispatchInfo.SetRemoteStackTrace(causa, $"   at Remoto({TextoSensible})");
        throw causa;
    }

    private sealed class ExcepcionConMensajeQueFalla : Exception
    {
        public override string Message => throw new NotSupportedException("Mensaje no disponible");
    }

    private sealed class ProveedorLogsConAmbito : ILoggerProvider, ISupportExternalScope
    {
        private IExternalScopeProvider _scopes = new LoggerExternalScopeProvider();

        public ConcurrentQueue<(string Mensaje, Exception? Excepcion, IReadOnlyList<KeyValuePair<string, object?>> Ambitos)> Registros { get; } = [];

        public void SetScopeProvider(IExternalScopeProvider scopeProvider) => _scopes = scopeProvider;

        public ILogger CreateLogger(string categoryName) => new LoggerConAmbito(Registros, () => _scopes);

        public void Dispose()
        {
        }

        private sealed class LoggerConAmbito(
            ConcurrentQueue<(string Mensaje, Exception? Excepcion, IReadOnlyList<KeyValuePair<string, object?>> Ambitos)> registros,
            Func<IExternalScopeProvider> obtenerScopes) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull =>
                obtenerScopes().Push(state);

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                var props = new List<KeyValuePair<string, object?>>();
                obtenerScopes().ForEachScope(static (scope, lista) =>
                {
                    if (scope is IEnumerable<KeyValuePair<string, object?>> kvs)
                    {
                        lista.AddRange(kvs);
                    }
                }, props);
                registros.Enqueue((formatter(state, exception), exception, props));
            }
        }
    }

    private sealed class ProveedorLogsMemoria : ILoggerProvider
    {
        public ConcurrentBag<string> Mensajes { get; } = [];

        public ILogger CreateLogger(string categoryName) => new LoggerMemoria(Mensajes);

        public void Dispose()
        {
        }

        private sealed class LoggerMemoria(ConcurrentBag<string> mensajes) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
                mensajes.Add(formatter(state, exception));
        }
    }

    [GeneratedRegex(@"\.\s*Log(Information|Warning|Error|Critical|Debug|Trace)\s*\(")]
    private static partial Regex LlamadaDirectaLog();
}
