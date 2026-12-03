using SICAFIN.Aplicacion.D12;
using SICAFIN.Infraestructura.Datos.Repositorios.ProductosYAhorro;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.D12;

/// <summary>Registra el módulo D12 de Normas y parámetros (<c>CU-D12.1</c>).</summary>
public sealed class ModuloNormasYParametros : IModuloServicio
{
    public void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion)
    {
        servicios.AddScoped<IProductoFinancieroRepositorio, ProductoFinancieroRepositorio>();
        servicios.AddScoped<IComponenteAhorroRepositorio, ComponenteAhorroRepositorio>();
        servicios.AddScoped<ServicioDefinirProductoDeAhorro>();
    }

    public void MapearEndpoints(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGrpcService<NormasYParametrosGrpc>().RequireRateLimiting(ServidorGrpc.PoliticaTasaCriticos);
}
