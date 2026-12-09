using Microsoft.Extensions.DependencyInjection.Extensions;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.PrevencionLavado;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Gobierno;
using SICAFIN.Aplicacion.Puertos.PrevencionLavado;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.Gobierno;
using SICAFIN.Infraestructura.Datos.Repositorios.PrevencionLavado;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.PrevencionLavado;

/// <summary>Registro modular de dependencias y endpoint gRPC para prevención de lavado de activos.</summary>
public sealed class ModuloPrevencionDeLavado : IModuloServicio
{
    public void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        ArgumentNullException.ThrowIfNull(configuracion);

        servicios.TryAddScoped<EjecutorComandoIdempotente>();
        servicios.TryAddScoped<ISesionUsuarioRepositorio, SesionUsuarioRepositorio>();
        servicios.AddScoped<IListaControlRepositorio, ListaControlRepositorio>();
        servicios.AddScoped<IFactorRiesgoRepositorio, FactorRiesgoRepositorio>();
        servicios.AddScoped<ISenalAlertaRepositorio, SenalAlertaRepositorio>();
        servicios.AddScoped<IContraparteRepositorio, ContraparteRepositorio>();
        servicios.AddScoped<IAlertaLavadoRepositorio, AlertaLavadoRepositorio>();
        servicios.AddScoped<IReporteRosRepositorio, ReporteRosRepositorio>();
        servicios.AddScoped<IReporteResuRepositorio, ReporteResuRepositorio>();
        servicios.AddScoped<IFormularioLicitudRepositorio, FormularioLicitudRepositorio>();
        servicios.AddScoped<IControlLavadoRepositorio, ControlLavadoRepositorio>();
        servicios.TryAddScoped<IOficialCumplimientoRepositorio, OficialCumplimientoRepositorio>();
        servicios.AddScoped<IPlanPrevencionRepositorio, PlanPrevencionRepositorio>();
        servicios.AddScoped<ServicioMantenerListasFactoresYSenalesDeAlerta>();
        servicios.AddScoped<ServicioAplicarDebidaDiligencia>();
        servicios.AddScoped<ServicioControlLavadoEnEfectivo>();
        servicios.AddScoped<ServicioAnalizarAlerta>();
        servicios.AddScoped<ServicioGenerarROSYRegistrarSuEnvioManual>();
        servicios.AddScoped<ServicioGenerarResuYRegistrarSuEnvioManual>();
        servicios.AddScoped<ServicioPlanificarYCapacitarEnPrevencion>();
    }

    public void MapearEndpoints(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        endpoints.MapGrpcService<PrevencionDeLavadoGrpc>()
            .RequireRateLimiting(ServidorGrpc.PoliticaTasaCriticos);
    }
}
