using Microsoft.Extensions.DependencyInjection.Extensions;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D10;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ReportesEIndicadores;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.ContabilidadYNomina;
using SICAFIN.Infraestructura.Datos.Repositorios.ReportesEIndicadores;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Infraestructura.Reportes;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.D10;

/// <summary>
/// Registro modular de dependencias y endpoint gRPC para <c>D10 Reportes e indicadores</c>
/// (<c>CU-D10.1</c>, <c>CU-D10.3</c>, <c>CU-D10.4</c>, <c>CU-D10.6</c>, <c>CU-D10.7</c>;
/// descubierto automáticamente por <see cref="RegistroServicios"/>).
/// </summary>
public sealed class ModuloReportesEIndicadores : IModuloServicio
{
    /// <inheritdoc />
    public void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        ArgumentNullException.ThrowIfNull(configuracion);

        servicios.TryAddScoped<EjecutorComandoIdempotente>();
        servicios.TryAddScoped<ISesionUsuarioRepositorio, SesionUsuarioRepositorio>();
        servicios.TryAddScoped<IConsultasContables>(sp => new ConsultasContables(
            sp.GetRequiredService<ConsultaSql>(),
            reloj: sp.GetRequiredService<TimeProvider>()));
        servicios.TryAddSingleton<IExportadorReporte>(sp => new ExportadorReporte(
            reloj: sp.GetRequiredService<TimeProvider>()));
        servicios.TryAddScoped<IReportesEIndicadoresRepositorio, ReportesEIndicadoresRepositorio>();

        servicios.AddScoped<ServicioConsultarOtrosReportesContables>();
        servicios.AddScoped<ServicioConsultarReportesContablesBasicos>();
        servicios.AddScoped<ServicioEmitirEstadosFinancieros>();
        servicios.AddScoped<ServicioConfigurarEstructurasDeReporte>();
        servicios.AddScoped<ServicioGenerarYRegistrarEnvioDeEstructura>();
    }

    /// <inheritdoc />
    public void MapearEndpoints(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        endpoints.MapGrpcService<ReportesEIndicadoresGrpc>()
            .RequireRateLimiting(ServidorGrpc.PoliticaTasaCriticos);
    }
}
