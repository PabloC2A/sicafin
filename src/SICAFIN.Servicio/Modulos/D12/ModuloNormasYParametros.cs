using Microsoft.Extensions.DependencyInjection.Extensions;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D12;
using SICAFIN.Aplicacion.Puertos.NormasYParametros;
using SICAFIN.Aplicacion.Puertos.TiposCompartidos;
using SICAFIN.Infraestructura.Datos.Repositorios.CalificacionYProvisiones;
using SICAFIN.Infraestructura.Datos.Repositorios.CreditoYCobranza;
using SICAFIN.Infraestructura.Datos.Repositorios.NormasYParametros;
using SICAFIN.Infraestructura.Datos.Repositorios.OriginacionDeCredito;
using SICAFIN.Infraestructura.Datos.Repositorios.ProductosYAhorro;
using SICAFIN.Infraestructura.Datos.Repositorios.RegulacionYLimites;
using SICAFIN.Infraestructura.Datos.Repositorios.ReportesEIndicadores;
using SICAFIN.Infraestructura.Datos.Repositorios.TiposCompartidos;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.D12;

/// <summary>Registra el módulo D12 de Normas y parámetros (<c>CU-D12.1</c>, <c>CU-D12.2</c>, <c>CU-D12.3</c>, <c>CU-D12.4</c>, <c>CU-D12.5</c>, <c>CU-D12.6</c>, <c>CU-D12.7</c> y <c>CU-D12.8</c>).</summary>
public sealed class ModuloNormasYParametros : IModuloServicio
{
    public void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        ArgumentNullException.ThrowIfNull(configuracion);

        servicios.TryAddScoped<EjecutorComandoIdempotente>();
        servicios.TryAddScoped<IArchivoDigitalRepositorio, ArchivoDigitalRepositorio>();
        servicios.AddScoped<IProductoFinancieroRepositorio, ProductoFinancieroRepositorio>();
        servicios.AddScoped<IComponenteAhorroRepositorio, ComponenteAhorroRepositorio>();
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
