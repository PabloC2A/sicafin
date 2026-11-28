using SICAFIN.Aplicacion.D8;
using SICAFIN.Infraestructura.Datos.Repositorios.ContabilidadYNomina;
using SICAFIN.Infraestructura.Operacion;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.D8;

/// <summary>Registra las operaciones del módulo de Contabilidad y cierre.</summary>
public sealed class ModuloContabilidadYCierre : IModuloServicio
{
    public void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion)
    {
        servicios.AddScoped<ICuentaContableRepositorio, CuentaContableRepositorio>();
        servicios.AddScoped<IMatrizContableRepositorio, MatrizContableRepositorio>();
        servicios.AddScoped<IConceptoNominaRepositorio, ConceptoNominaRepositorio>();
        servicios.AddSingleton<ILectorPlanCuentas, ImportadorApertura>();
        servicios.AddScoped<ServicioMantenerPlanDeCuentasYMatrizContable>();
    }

    public void MapearEndpoints(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGrpcService<ContabilidadYCierreGrpc>().RequireRateLimiting(ServidorGrpc.PoliticaTasaCriticos);
}
