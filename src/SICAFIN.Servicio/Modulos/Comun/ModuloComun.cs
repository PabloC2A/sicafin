using System.Globalization;
using System.Text.RegularExpressions;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.RegulacionYLimites;
using SICAFIN.Contratos.Comun;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaYTesoreria;
using SICAFIN.Infraestructura.Datos.Repositorios.ContabilidadYNomina;
using SICAFIN.Infraestructura.Datos.Repositorios.RegulacionYLimites;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Servicio.Modulos.Comun;

/// <summary>
/// Registro de piezas transversales compartidas del servicio: fábrica SQLite3MC, unidad de trabajo,
/// manejadores Dapper, consultas SQL, parámetros vigentes, reloj único, sesión y servicio gRPC común
/// (U-01 CA-11, CA-14).
/// </summary>
public sealed partial class ModuloComun : IModuloServicio
{
    /// <inheritdoc />
    public void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        ArgumentNullException.ThrowIfNull(configuracion);

        ManejadoresDeTipo.Registrar();

        servicios.TryAddSingleton(TimeProvider.System);
        servicios.AddSingleton<IValidateOptions<OpcionesSeguridad>, ValidadorOpcionesSeguridad>();
        servicios.AddOptions<OpcionesSeguridad>()
            .Bind(configuracion.GetSection("Seguridad"))
            .ValidateOnStart();
        servicios.AddSingleton<ISesion, SesionActual>();
        servicios.AddSingleton<ValidadorSesion>();

        servicios.AddSingleton<ITraductorErrores>(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<TraductorErrores>>();
            return new TraductorErrores((codigo, codigoMotor, detalle) =>
                LogRechazoTraducido(logger, codigo, codigoMotor, SanitizarDetalle(detalle)));
        });

        servicios.AddSingleton(sp =>
        {
            var seccion = configuracion.GetSection("Datos");
            var ruta = seccion["RutaBase"];
            if (string.IsNullOrWhiteSpace(ruta))
            {
                throw new ErrorConexion("Falta configurar Datos:RutaBase para abrir la base de datos.");
            }

            var proteccion = ResolverProteccionClave(seccion["Proteccion"]);
            var entorno = sp.GetService<IHostEnvironment>();
            if (proteccion == ProteccionClave.Ninguna && entorno?.IsDevelopment() != true)
            {
                throw new InvalidOperationException(
                    "No se permite Datos:Proteccion=Ninguna fuera del entorno Development; proteja Datos:ClaveBase con DPAPI (ADR-031).");
            }

            var opciones = new OpcionesConexion
            {
                RutaBase = ruta,
                ClaveBase = seccion["ClaveBase"],
                Proteccion = proteccion,
                VersionEsquemaEsperada = configuracion.GetValue("Datos:VersionEsquemaEsperada", FabricaConexiones.VersionEsquemaActual),
            };

            var fabrica = new FabricaConexiones(opciones, SesionActual.ObtenerSesionSql);
            var arranque = fabrica.VerificarArranque();
            if (arranque.Estado == EstadoArranque.Fallido)
            {
                throw new ErrorConexion("La verificación de arranque falló: " + string.Join(" | ", arranque.Fallas));
            }

            return fabrica;
        });

        servicios.AddScoped<ConsultaSql>();
        servicios.AddScoped<IUnidadDeTrabajo>(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<UnidadDeTrabajo>>();
            return new UnidadDeTrabajo(
                sp.GetRequiredService<FabricaConexiones>(),
                sp.GetRequiredService<ITraductorErrores>(),
                sp.GetRequiredService<TimeProvider>(),
                (tipo, detalle) => LogEventoPersistencia(logger, tipo, detalle));
        });
        servicios.AddScoped<IParametrosVigentes, ParametrosVigentes>();
        servicios.AddScoped<IAsientoContableRepositorio, AsientoContableRepositorio>();
        servicios.AddScoped<ITransaccionRepositorio, TransaccionRepositorio>();
        servicios.AddScoped<Contabilizar>();
        servicios.AddScoped<ILimitesNormativosRepositorio, LimitesNormativosRepositorio>();
        servicios.AddScoped<VerificarLimites>();
    }

    /// <inheritdoc />
    public void MapearEndpoints(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        endpoints.MapGrpcService<ServicioComunGrpc>().RequireRateLimiting(ServidorGrpc.PoliticaTasaCriticos);
    }

    private static ProteccionClave ResolverProteccionClave(string? valorConfigurado)
    {
        if (valorConfigurado is null)
        {
            return ProteccionClave.Dpapi;
        }

        var limpio = valorConfigurado.Trim();
        if (string.IsNullOrEmpty(limpio)
            || !Enum.TryParse<ProteccionClave>(limpio, ignoreCase: true, out var parsed)
            || !Enum.IsDefined(parsed)
            || !string.Equals(parsed.ToString(), limpio, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Valor no válido en Datos:Proteccion; use 'Dpapi' o 'Ninguna'.");
        }

        return parsed;
    }

    internal static string SanitizarDetalle(string? detalle)
    {
        if (string.IsNullOrWhiteSpace(detalle))
        {
            return "(sin detalle)";
        }

        var sinControles = new string(detalle.Select(static c => char.IsControl(c) ? ' ' : c).ToArray()).Trim();
        var redactado = DatosSensibles().Replace(sinControles, "${clave}=[REDACTADO]");
        redactado = HashesYClaves().Replace(redactado, "[REDACTADO]");

        const int longitudMaxima = 512;
        return redactado.Length <= longitudMaxima
            ? redactado
            : string.Concat(redactado.AsSpan(0, longitudMaxima), "...");
    }

    [LoggerMessage(EventId = 2001, Level = LogLevel.Warning, Message = "Rechazo de base de datos traducido al código {Codigo} (motor {CodigoMotor}): {Detalle}.")]
    private static partial void LogRechazoTraducido(ILogger logger, string codigo, int codigoMotor, string detalle);

    [LoggerMessage(EventId = 2002, Level = LogLevel.Information, Message = "Evento de persistencia {Tipo}: {Detalle}.")]
    private static partial void LogEventoPersistencia(ILogger logger, string tipo, string detalle);

    [GeneratedRegex(@"(?<clave>Password|Pwd|ClaveBase|Contrasenia|Token|sicafin-sesion)[""']?\s*[:=]\s*(?:'[^']*(?:'|$)|""[^""]*(?:""|$)|[^\s;,}'""]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DatosSensibles();

    [GeneratedRegex(@"\$argon2id\$[^\s'""]+|x'[0-9a-fA-F]{16,}'", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HashesYClaves();
}

/// <summary>Implementación gRPC del servicio común para verificación de comandos inciertos (U-01 CA-13).</summary>
public sealed class ServicioComunGrpc(IUnidadDeTrabajo unidadDeTrabajo, ISesion sesion) : ServicioComun.ServicioComunBase
{
    /// <inheritdoc />
    public override async Task<ConsultaEstadoComandoRespuesta> ConsultarEstadoComando(
        ConsultaEstadoComandoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId))
        {
            return new ConsultaEstadoComandoRespuesta
            {
                Encontrado = false,
                Error = new Error
                {
                    Codigo = "E-COM-COMANDO-ID",
                    Mensaje = "El identificador del comando no tiene el formato UUID requerido.",
                    Tipo = TipoError.Funcional,
                },
            };
        }

        var procesado = await unidadDeTrabajo.YaProcesado(comandoId, context.CancellationToken).ConfigureAwait(false);
        if (procesado is null || sesion.UsuarioId is not { } usuarioActual || procesado.UsuarioId != usuarioActual)
        {
            return new ConsultaEstadoComandoRespuesta { Encontrado = false };
        }

        return new ConsultaEstadoComandoRespuesta
        {
            Encontrado = true,
            Operacion = procesado.Operacion,
            EntidadTabla = procesado.EntidadTabla,
            RegistroId = procesado.RegistroId,
            ResultadoJson = procesado.ResultadoJson,
            ProcesadoEnUtc = procesado.ProcesadoEnUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
        };
    }
}
