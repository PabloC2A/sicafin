using Microsoft.Extensions.DependencyInjection.Extensions;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Catalogos;
using SICAFIN.Aplicacion.Puertos.Regulacion;
using SICAFIN.Aplicacion.Regulacion;
using SICAFIN.Infraestructura.Datos.Repositorios.Ahorro;
using SICAFIN.Infraestructura.Datos.Repositorios.Catalogos;
using SICAFIN.Infraestructura.Datos.Repositorios.Cobranza;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.Credito;
using SICAFIN.Infraestructura.Datos.Repositorios.Regulacion;
using SICAFIN.Infraestructura.Datos.Repositorios.Reportes;
using SICAFIN.Infraestructura.Datos.Repositorios.RiesgoCrediticio;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.Regulacion;

/// <summary>Registra el módulo de Normas y parámetros.</summary>
public sealed class ModuloNormasYParametros : IModuloServicio
{
    public void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        ArgumentNullException.ThrowIfNull(configuracion);

        servicios.TryAddScoped<EjecutorComandoIdempotente>();
        servicios.TryAddScoped<IArchivoDigitalRepositorio, ArchivoDigitalRepositorio>();
        servicios.TryAddScoped<IUsuarioAccesoRepositorio, UsuarioRepositorio>();
        servicios.AddScoped<IProductoFinancieroRepositorio, ProductoFinancieroRepositorio>();
        servicios.AddScoped<ICondicionesAhorroRepositorio, CondicionesAhorroRepositorio>();
        servicios.AddScoped<ICanalPagoRepositorio, CanalPagoRepositorio>();
        servicios.AddScoped<IParametroNormativoRepositorio, ParametroNormativoRepositorio>();
        servicios.AddScoped<ISegmentoCreditoRepositorio, SegmentoCreditoRepositorio>();
        servicios.AddScoped<IProductoCreditoRepositorio, ProductoCreditoRepositorio>();
        servicios.AddScoped<IManualCreditoRepositorio, ManualCreditoRepositorio>();
        servicios.AddScoped<INivelAprobacionRepositorio, NivelAprobacionRepositorio>();
        servicios.AddScoped<IRequisitoDocumentalRepositorio, RequisitoDocumentalRepositorio>();
        servicios.AddScoped<IMedidaAlivioRepositorio, MedidaAlivioRepositorio>();
        servicios.AddScoped<IRequisitoCargoRepositorio, RequisitoCargoRepositorio>();
        servicios.AddScoped<IFeriadoRepositorio, FeriadoRepositorio>();
        servicios.AddScoped<IMatrizCalificacionRepositorio, MatrizCalificacionRepositorio>();
        servicios.AddScoped<IPoliticaProvisionRepositorio, PoliticaProvisionRepositorio>();
        servicios.AddScoped<IReglaCumplimientoRepositorio, ReglaCumplimientoRepositorio>();
        servicios.AddScoped<INormaRepositorio, NormaRepositorio>();
        servicios.AddScoped<IArticuloNormaRepositorio, ArticuloNormaRepositorio>();
        servicios.AddScoped<IConflictoNormativoRepositorio, ConflictoNormativoRepositorio>();
        servicios.AddScoped<IObligacionReporteRepositorio, ObligacionReporteRepositorio>();
        servicios.AddScoped<IAlertaCumplimientoRepositorio, AlertaCumplimientoRepositorio>();
        servicios.AddScoped<IReferenciasRegulacionRepositorio, ReferenciasRegulacionRepositorio>();
        servicios.AddScoped<IConsultarTasasAlivioYRequisitosRepositorio, TasasAlivioYRequisitosRepositorio>();
        servicios.AddScoped<ServicioConsultarReferenciasRegulacion>();
        servicios.AddScoped<ServicioConsultarTasasAlivioYRequisitos>();
        servicios.AddScoped<ServicioDefinirProductoDeAhorro>();
        servicios.AddScoped<ServicioDefinirProductoDeCredito>();
        servicios.AddScoped<ServicioConfigurarCanalesDePago>();
        servicios.AddScoped<ServicioMantenerManualDeCredito>();
        servicios.AddScoped<ServicioVersionarParametroNormativo>();
        servicios.AddScoped<ServicioFijarPoliticasDeRiesgoYCumplimiento>();
        servicios.AddScoped<ServicioRegistrarNormaYObligaciones>();
        servicios.AddScoped<ServicioAtenderAlertasDeCumplimiento>();
    }

    public void MapearEndpoints(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGrpcService<NormasYParametrosGrpc>().RequireRateLimiting(ServidorGrpc.PoliticaTasaCriticos);
}
