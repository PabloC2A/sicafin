using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Grpc.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Catalogos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Regulacion;
using SICAFIN.Contratos.Comun;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaOperativa;
using SICAFIN.Infraestructura.Datos.Repositorios.Catalogos;
using SICAFIN.Infraestructura.Datos.Repositorios.Contabilidad;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.Regulacion;
using SICAFIN.Infraestructura.Operacion;
using SICAFIN.Infraestructura.Reportes;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Servicio.Modulos.Comun;

/// <summary>
/// Registro de piezas transversales compartidas del servicio: fábrica SQLite3MC, unidad de trabajo,
/// manejadores Dapper, consultas SQL, parámetros vigentes, reloj único, sesión y servicio gRPC común
///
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
        servicios.AddSingleton<IRepositorioValidacionSesion, RepositorioValidacionSesion>();
        servicios.AddSingleton<ValidadorSesion>();

        servicios.AddSingleton<ITraductorErrores>(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<TraductorErrores>>();
            return new TraductorErrores(registrarConExcepcion: (codigo, codigoMotor, detalle, excepcion) =>
                LogRechazoTraducido(
                    logger,
                    codigo,
                    codigoMotor,
                    SanitizarDetalle(detalle),
                    SanitizarExcepcion(excepcion)));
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
                    "No se permite Datos:Proteccion=Ninguna fuera del entorno Development; proteja Datos:ClaveBase con DPAPI.");
            }

            var opciones = new OpcionesConexion
            {
                RutaBase = ruta,
                ClaveBase = seccion["ClaveBase"],
                Proteccion = proteccion,
                VersionEsquemaEsperada = configuracion.GetValue("Datos:VersionEsquemaEsperada", FabricaConexiones.VersionEsquemaActual),
            };

            opciones = FabricaConexiones.RecuperarRotacionPendiente(
                opciones,
                ResolverRutaConfiguracionRotacion(configuracion, proteccion));
            var fabrica = new FabricaConexiones(opciones, SesionActual.ObtenerSesionSql);
            var arranque = fabrica.VerificarArranque();
            if (arranque.Estado == EstadoArranque.Fallido)
            {
                throw new ErrorConexion("La verificación de arranque falló: " + string.Join(" | ", arranque.Fallas));
            }

            return fabrica;
        });

        servicios.TryAddSingleton<IAlmacenArchivoDigital>(sp =>
        {
            var directorioConfigurado = configuracion["AlmacenArchivos:Directorio"];
            if (!string.IsNullOrWhiteSpace(directorioConfigurado))
            {
                return new AlmacenArchivoDigitalLocal(directorioConfigurado);
            }

            var rutaBase = configuracion["Datos:RutaBase"]
                ?? Environment.GetEnvironmentVariable("SICAFIN_RUTA_BD")
                ?? sp.GetService<FabricaConexiones>()?.Opciones.RutaBase;

            var carpetaBase = string.IsNullOrWhiteSpace(rutaBase)
                ? AppContext.BaseDirectory
                : Path.GetDirectoryName(Path.GetFullPath(rutaBase)) ?? AppContext.BaseDirectory;

            return new AlmacenArchivoDigitalLocal(Path.Combine(carpetaBase, "archivos_digitales"));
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
        servicios.AddSingleton<IRespaldoBase, RespaldoBase>();
        servicios.AddSingleton<IActualizadorBase>(sp =>
        {
            var fabrica = sp.GetRequiredService<FabricaConexiones>();
            var respaldo = sp.GetRequiredService<IRespaldoBase>();
            var scripts = CargarScriptsMigracion(configuracion["Datos:DirectorioMigraciones"]);
            return ActualizadorBase.ConMigracionesIncluidas(fabrica, scripts, respaldo);
        });
        servicios.TryAddScoped<ISesionUsuarioRepositorio, SesionUsuarioRepositorio>();
        servicios.TryAddScoped<IContextoActor, ContextoActor>();
        servicios.TryAddScoped<EjecutorComandoIdempotente>();
        servicios.TryAddScoped<EjecutorConsultaAutorizada>();
        servicios.TryAddScoped<EvaluadorControlLavado>();
        servicios.TryAddScoped<IConsultasContables>(sp => new ConsultasContables(
            sp.GetRequiredService<ConsultaSql>(),
            reloj: sp.GetRequiredService<TimeProvider>()));
        servicios.TryAddSingleton<IExportadorReporte>(sp => new ExportadorReporte(
            reloj: sp.GetRequiredService<TimeProvider>()));
        servicios.AddScoped(sp => new PresentarReporte(
            sp.GetRequiredService<IConsultasContables>(),
            sp.GetRequiredService<IExportadorReporte>(),
            sp.GetRequiredService<IUnidadDeTrabajo>(),
            sp.GetRequiredService<ISesion>(),
            sp.GetRequiredService<ISesionUsuarioRepositorio>(),
            sp.GetRequiredService<TimeProvider>()));
    }

    /// <inheritdoc />
    public void MapearEndpoints(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        endpoints.MapGrpcService<ServicioComunGrpc>().RequireRateLimiting(ServidorGrpc.PoliticaTasaCriticos);
        endpoints.MapGrpcService<ReportesGrpc>().RequireRateLimiting(ServidorGrpc.PoliticaTasaCriticos);
    }

    /// <summary>Identifica el archivo que aporta la clave efectiva; una anulación no se atribuye a un JSON anterior.</summary>
    internal static string? ResolverRutaConfiguracionRotacion(IConfiguration configuracion, ProteccionClave proteccion)
    {
        if (configuracion is not IConfigurationRoot raiz)
        {
            return null;
        }

        var proveedorClave = raiz.Providers.LastOrDefault(static proveedor => proveedor.TryGet("Datos:ClaveBase", out _));
        if (proveedorClave is not JsonConfigurationProvider json ||
            json.Source.FileProvider is not PhysicalFileProvider proveedorArchivos ||
            string.IsNullOrEmpty(json.Source.Path))
        {
            return null;
        }

        if (proteccion == ProteccionClave.Ninguna &&
            !ReferenceEquals(proveedorClave, raiz.Providers.LastOrDefault(static proveedor => proveedor.TryGet("Datos:Proteccion", out _))))
        {
            // El mismo archivo debe poder persistir la transición a DPAPI sin que otro proveedor la anule.
            return null;
        }

        var archivo = proveedorArchivos.GetFileInfo(json.Source.Path);
        return archivo.Exists && archivo.PhysicalPath is { } ruta ? Path.GetFullPath(ruta) : null;
    }

    private static Dictionary<int, string> CargarScriptsMigracion(string? directorio)
    {
        var scripts = new Dictionary<int, string>();
        if (string.IsNullOrWhiteSpace(directorio) || !Directory.Exists(directorio))
        {
            return scripts;
        }

        foreach (var archivo in Directory.EnumerateFiles(directorio, "*.sql", SearchOption.TopDirectoryOnly).OrderBy(static f => f, StringComparer.OrdinalIgnoreCase))
        {
            var nombre = Path.GetFileNameWithoutExtension(archivo);
            var digitos = new string(nombre.TrimStart('v', 'V').TakeWhile(char.IsDigit).ToArray());
            if (int.TryParse(digitos, NumberStyles.None, CultureInfo.InvariantCulture, out var version) && version > 0)
            {
                scripts[version] = File.ReadAllText(archivo, Encoding.UTF8);
            }
        }

        return scripts;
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

        const int limiteAnalisis = 4096;
        var entradaAcotada = detalle.Length <= limiteAnalisis
            ? detalle
            : detalle[..limiteAnalisis];

        var sinControles = new string(entradaAcotada.Select(static c => char.IsControl(c) ? ' ' : c).ToArray()).Trim();
        var redactado = DatosSensibles().Replace(sinControles, "${clave}=[REDACTADO]");
        redactado = HashesYClaves().Replace(redactado, "[REDACTADO]");
        redactado = IdentificacionesYCorreos().Replace(redactado, static m =>
            m.Groups["preservar"].Success ? m.Value : "[REDACTADO]");

        const int longitudMaxima = 512;
        return redactado.Length <= longitudMaxima
            ? redactado
            : string.Concat(redactado.AsSpan(0, longitudMaxima), "...");
    }

    private static ExcepcionSanitizada? SanitizarExcepcion(Exception? excepcion, int profundidad = 0)
    {
        if (excepcion is null || profundidad >= 8)
        {
            return null;
        }

        // Ningún Message se copia: puede llevar datos personales o secretos que no reconoce un patrón.
        var mensajeSeguro = excepcion is SqliteException sqlite
            ? string.Create(
                CultureInfo.InvariantCulture,
                $"código de motor {sqlite.SqliteErrorCode}/{sqlite.SqliteExtendedErrorCode}")
            : string.Empty;
        var tipoOriginal = excepcion.GetType().FullName ?? excepcion.GetType().Name;

        if (excepcion is AggregateException agregada && agregada.InnerExceptions.Count > 1)
        {
            var internas = agregada.InnerExceptions
                .Select(e => SanitizarExcepcion(e, profundidad + 1))
                .Where(static e => e is not null)
                .Cast<Exception>()
                .ToArray();
            return new ExcepcionSanitizada(tipoOriginal, mensajeSeguro, ConstruirTrazaSegura(excepcion), internas.FirstOrDefault(), internas);
        }

        var interna = SanitizarExcepcion(excepcion.InnerException, profundidad + 1);
        return new ExcepcionSanitizada(tipoOriginal, mensajeSeguro, ConstruirTrazaSegura(excepcion), interna, []);
    }

    /// <summary>
    /// Reconstruye la traza solo con marcos propios (tipo, método y línea), sin texto libre ni rutas
    /// de la traza original.
    /// </summary>
    private static string? ConstruirTrazaSegura(Exception excepcion)
    {
        try
        {
            var marcos = new StackTrace(excepcion, fNeedFileInfo: true)
                .GetFrames()
                .Select(static marco => (Metodo: DiagnosticMethodInfo.Create(marco), Linea: marco.GetFileLineNumber()))
                .Where(static m => m.Metodo?.DeclaringTypeName.StartsWith("SICAFIN.", StringComparison.Ordinal) == true)
                .Select(static m => string.Create(
                    CultureInfo.InvariantCulture,
                    $"   en {m.Metodo!.DeclaringTypeName}.{m.Metodo.Name} (línea {m.Linea})"));

            var traza = string.Join(Environment.NewLine, marcos);
            return traza.Length == 0 ? null : traza;
        }
        catch (Exception)
        {
            // Registrar un fallo nunca puede reemplazar el error original.
            return null;
        }
    }

    [LoggerMessage(EventId = 2001, Level = LogLevel.Warning, Message = "Rechazo de base de datos traducido al código {Codigo} (motor {CodigoMotor}): {Detalle}.")]
    private static partial void LogRechazoTraducido(ILogger logger, string codigo, int codigoMotor, string detalle, Exception? excepcion);

    [LoggerMessage(EventId = 2002, Level = LogLevel.Information, Message = "Evento de persistencia {Tipo}: {Detalle}.")]
    private static partial void LogEventoPersistencia(ILogger logger, string tipo, string detalle);

    [GeneratedRegex(@"(?<clave>Password|Pwd|ClaveBase|Contrasenia[A-Za-z0-9_]*|Token|sicafin-sesion)[""']?\s*[:=]\s*(?:'[^']*(?:'|$)|""[^""]*(?:""|$)|[^\s;,}'""]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DatosSensibles();

    [GeneratedRegex(@"\$argon2id\$[^\s'""]+|x'[0-9a-fA-F]{16,}'", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HashesYClaves();

    [GeneratedRegex(
        @"(?<correo>[A-Za-z0-9._%+\-]+@[A-Za-z0-9\-]+(?:\.[A-Za-z0-9\-]+)*\.[A-Za-z]{2,}\b)|(?<preservar>[0-9a-fA-F]{8}-(?:[0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12}|(?<![0-9a-fA-F])[0-9a-fA-F]{32,}(?![0-9a-fA-F])|\bE-[A-Z0-9]+(?:-[A-Z0-9]+)+\b)|(?<identificacion>(?<!\d)\d{10,13}(?!\d))",
        RegexOptions.CultureInvariant)]
    private static partial Regex IdentificacionesYCorreos();

    private sealed class ExcepcionSanitizada(
        string tipoOriginal,
        string mensajeSeguro,
        string? trazaSegura,
        Exception? interna,
        Exception[] internasAdicionales) : Exception(mensajeSeguro, interna)
    {
        public override string? StackTrace => trazaSegura;

        public override string ToString()
        {
            var sb = new StringBuilder();
            sb.Append(tipoOriginal);
            if (!string.IsNullOrEmpty(Message))
            {
                sb.Append(": ").Append(Message);
            }

            if (internasAdicionales.Length > 1)
            {
                for (var i = 0; i < internasAdicionales.Length; i++)
                {
                    sb.Append(Environment.NewLine)
                        .Append(" ---> (Inner Exception #").Append(i).Append(") ")
                        .Append(internasAdicionales[i])
                        .Append("<---");
                }
            }
            else if (InnerException is not null)
            {
                sb.Append(Environment.NewLine)
                    .Append(" ---> ").Append(InnerException)
                    .Append(Environment.NewLine)
                    .Append("   --- End of inner exception stack trace ---");
            }

            if (trazaSegura is not null)
            {
                sb.Append(Environment.NewLine).Append(trazaSegura);
            }

            return sb.ToString();
        }
    }
}

/// <summary>Implementación gRPC del servicio común para verificación de comandos, salud y contexto de sesión.</summary>
public sealed class ServicioComunGrpc(
    IUnidadDeTrabajo unidadDeTrabajo,
    ISesion sesion,
    ISesionUsuarioRepositorio? sesiones = null,
    TimeProvider? reloj = null) : ServicioComun.ServicioComunBase
{
    private readonly TimeProvider _reloj = reloj ?? TimeProvider.System;

    /// <inheritdoc />
    [AllowAnonymous]
    public override Task<VerificarSaludRespuesta> VerificarSalud(
        VerificarSaludSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var ahoraUtc = _reloj.GetUtcNow();
        var fechaOperativa = RelojNegocio.FechaActual(_reloj);
        return Task.FromResult(new VerificarSaludRespuesta
        {
            Saludable = true,
            Estado = "OPERATIVO",
            HoraServidorUtc = ahoraUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
            FechaOperativa = fechaOperativa.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        });
    }

    /// <inheritdoc />
    public override async Task<ObtenerContextoSesionRespuesta> ObtenerContextoSesion(
        ObtenerContextoSesionSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!sesion.Autenticada || sesion.EsSistema || sesion.UsuarioId is not { } usuarioId || usuarioId == Guid.Empty)
        {
            return new ObtenerContextoSesionRespuesta
            {
                Exito = false,
                Error = new Error
                {
                    Codigo = "E-SEG-SESION-REQUERIDA",
                    Mensaje = "Se requiere una sesión de usuario humano válida.",
                    Tipo = TipoError.Funcional,
                },
            };
        }

        var respuesta = new ObtenerContextoSesionRespuesta
        {
            Exito = true,
            UsuarioId = usuarioId.ToString("D"),
            NombreUsuario = sesion.NombreUsuario ?? string.Empty,
            FechaOperativa = RelojNegocio.FechaActual(_reloj).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        };

        if (sesiones is not null)
        {
            var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(usuarioId, context.CancellationToken).ConfigureAwait(false);
            respuesta.Roles.AddRange(rolesYPermisos.Roles);
            respuesta.Permisos.AddRange(rolesYPermisos.Permisos);
        }
        else
        {
            respuesta.Roles.AddRange(sesion.Roles);
        }

        return respuesta;
    }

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
