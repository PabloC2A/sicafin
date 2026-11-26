using System.Globalization;
using Grpc.Core;
using Microsoft.Extensions.Options;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Contratos.Comun;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Persistencia;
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

        servicios.AddSingleton(TimeProvider.System);
        servicios.AddSingleton<IValidateOptions<OpcionesSeguridad>, ValidadorOpcionesSeguridad>();
        servicios.AddOptions<OpcionesSeguridad>()
            .Bind(configuracion.GetSection("Seguridad"))
            .ValidateOnStart();
        servicios.AddSingleton<ISesion, SesionActual>();
        servicios.AddSingleton<ValidadorSesion>();

        servicios.AddSingleton<ITraductorErrores>(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<TraductorErroresRespaldo>>();
            return new TraductorErroresRespaldo((codigo, codigoMotor, _) =>
                LogRechazoTraducido(logger, codigo, codigoMotor));
        });

        servicios.AddSingleton(sp =>
        {
            var seccion = configuracion.GetSection("Datos");
            var ruta = seccion["RutaBase"];
            if (string.IsNullOrWhiteSpace(ruta))
            {
                throw new ErrorConexion("Falta configurar Datos:RutaBase para abrir la base de datos.");
            }

            var proteccion = Enum.TryParse<ProteccionClave>(seccion["Proteccion"], ignoreCase: true, out var parsed)
                ? parsed
                : ProteccionClave.Dpapi;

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
    }

    /// <inheritdoc />
    public void MapearEndpoints(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        endpoints.MapGrpcService<ServicioComunGrpc>().RequireRateLimiting(ServidorGrpc.PoliticaTasaCriticos);
    }

    [LoggerMessage(EventId = 2001, Level = LogLevel.Warning, Message = "Rechazo de base de datos traducido al código {Codigo} (motor {CodigoMotor}).")]
    private static partial void LogRechazoTraducido(ILogger logger, string codigo, int codigoMotor);

    [LoggerMessage(EventId = 2002, Level = LogLevel.Information, Message = "Evento de persistencia {Tipo}: {Detalle}.")]
    private static partial void LogEventoPersistencia(ILogger logger, string tipo, string detalle);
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
