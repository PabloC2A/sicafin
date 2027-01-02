using Microsoft.Extensions.DependencyInjection.Extensions;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Reportes;
using SICAFIN.Aplicacion.Reportes;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Contabilidad;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.Reportes;
using SICAFIN.Infraestructura.Reportes;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.Reportes;

/// <summary>
/// Registro modular de dependencias y endpoint gRPC para reportes e indicadores
///
/// descubierto automáticamente por <see cref="RegistroServicios"/>).
/// </summary>
public sealed partial class ModuloReportesEIndicadores : IModuloServicio
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "No se pudo consultar el bloque de tablero {Bloque} ({TipoError}).")]
    private static partial void LogBloqueTableroFallido(ILogger logger, string bloque, string tipoError);
    /// <inheritdoc />
    public void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        ArgumentNullException.ThrowIfNull(configuracion);

        servicios.TryAddScoped<EjecutorComandoIdempotente>();
        servicios.TryAddScoped<ISesionUsuarioRepositorio, SesionUsuarioRepositorio>();
        servicios.TryAddScoped<EjecutorConsultaAutorizada>();
        servicios.TryAddScoped<IConsultasContables>(sp => new ConsultasContables(
            sp.GetRequiredService<ConsultaSql>(),
            reloj: sp.GetRequiredService<TimeProvider>()));
        servicios.TryAddSingleton<IExportadorReporte>(sp => new ExportadorReporte(
            reloj: sp.GetRequiredService<TimeProvider>()));
        servicios.TryAddScoped<IReportesEIndicadoresRepositorio, ReportesEIndicadoresRepositorio>();
        servicios.TryAddScoped<ITableroIndicadoresRepositorio, TableroIndicadoresRepositorio>();

        servicios.AddScoped<ServicioConsultarOtrosReportesContables>();
        servicios.AddScoped<ServicioConsultarReportesContablesBasicos>();
        servicios.AddScoped<ServicioEmitirEstadosFinancieros>();
        servicios.AddScoped<IListarEmisionesFinancierasRepositorio, ListarEmisionesFinancierasRepositorio>();
        servicios.AddScoped<ServicioListarEmisionesFinancieras>();
        servicios.AddScoped<ServicioConfigurarEstructurasDeReporte>();
        servicios.AddScoped<ServicioGenerarYRegistrarEnvioDeEstructura>();
        servicios.AddScoped(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<ServicioObtenerResumenTableroPorRol>>();
            return new ServicioObtenerResumenTableroPorRol(
                sp.GetRequiredService<ISesion>(),
                sp.GetRequiredService<ISesionUsuarioRepositorio>(),
                sp.GetRequiredService<ITableroIndicadoresRepositorio>(),
                sp.GetRequiredService<ITraductorErrores>(),
                sp.GetRequiredService<TimeProvider>(),
                (bloque, tipoError) => LogBloqueTableroFallido(logger, bloque, tipoError));
        });
    }

    /// <inheritdoc />
    public void MapearEndpoints(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        endpoints.MapGrpcService<ReportesEIndicadoresGrpc>()
            .RequireRateLimiting(ServidorGrpc.PoliticaTasaCriticos);
        endpoints.MapGrpcService<TableroIndicadoresGrpc>()
            .RequireRateLimiting(ServidorGrpc.PoliticaTasaCriticos);
    }
}
