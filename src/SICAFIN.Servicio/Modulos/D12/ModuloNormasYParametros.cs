using Microsoft.Extensions.DependencyInjection.Extensions;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D12;
using SICAFIN.Aplicacion.Puertos.NormasYParametros;
using SICAFIN.Infraestructura.Datos.Repositorios.CreditoYCobranza;
using SICAFIN.Infraestructura.Datos.Repositorios.NormasYParametros;
using SICAFIN.Infraestructura.Datos.Repositorios.OriginacionDeCredito;
using SICAFIN.Infraestructura.Datos.Repositorios.ProductosYAhorro;
using SICAFIN.Infraestructura.Datos.Repositorios.RegulacionYLimites;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.D12;

/// <summary>Registra el módulo D12 de Normas y parámetros (<c>CU-D12.1</c>, <c>CU-D12.2</c>, <c>CU-D12.3</c> y <c>CU-D12.5</c>).</summary>
public sealed class ModuloNormasYParametros : IModuloServicio
{
    public void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        ArgumentNullException.ThrowIfNull(configuracion);

        servicios.TryAddScoped<EjecutorComandoIdempotente>();
        servicios.AddScoped<IProductoFinancieroRepositorio, ProductoFinancieroRepositorio>();
        servicios.AddScoped<IComponenteAhorroRepositorio, ComponenteAhorroRepositorio>();
        servicios.AddScoped<ICanalPagoRepositorio, CanalPagoRepositorio>();
        servicios.AddScoped<IParametroNormativoRepositorio, ParametroNormativoRepositorio>();
        servicios.AddScoped<ISegmentoCreditoRepositorio, SegmentoCreditoRepositorio>();
        servicios.AddScoped<IProductoCreditoRepositorio, ProductoCreditoRepositorio>();
        servicios.AddScoped<IMedidaAlivioRepositorio, MedidaAlivioRepositorio>();
        servicios.AddScoped<IRequisitoCargoRepositorio, RequisitoCargoRepositorio>();
        servicios.AddScoped<IFeriadoRepositorio, FeriadoRepositorio>();
        servicios.AddScoped<ServicioDefinirProductoDeAhorro>();
        servicios.AddScoped<ServicioDefinirProductoDeCredito>();
        servicios.AddScoped<ServicioConfigurarCanalesDePago>();
        servicios.AddScoped<ServicioVersionarParametroNormativo>();
    }

    public void MapearEndpoints(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGrpcService<NormasYParametrosGrpc>().RequireRateLimiting(ServidorGrpc.PoliticaTasaCriticos);
}
