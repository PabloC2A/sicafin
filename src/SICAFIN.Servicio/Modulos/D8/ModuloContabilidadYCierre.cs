using Microsoft.Extensions.DependencyInjection.Extensions;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D13;
using SICAFIN.Aplicacion.D8;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Ahorro;
using SICAFIN.Aplicacion.Puertos.CajaYTesoreria;
using SICAFIN.Aplicacion.Puertos.Contabilidad;
using SICAFIN.Aplicacion.Puertos.RegulacionYLimites;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Repositorios.Ahorro;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaYTesoreria;
using SICAFIN.Infraestructura.Datos.Repositorios.ContabilidadYNomina;
using SICAFIN.Infraestructura.Datos.Repositorios.PersonasSociosYOrganos;
using SICAFIN.Infraestructura.Datos.Repositorios.ProductosYAhorro;
using SICAFIN.Infraestructura.Datos.Repositorios.RegulacionYLimites;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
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
        servicios.TryAddScoped<EjecutorComandoIdempotente>();
        servicios.TryAddScoped<IAsientoManualRepositorio, AsientoContableRepositorio>();
        servicios.TryAddScoped<IAsientoCorreccionRepositorio, AsientoContableRepositorio>();
        servicios.TryAddScoped<IAsientoCierreRepositorio, AsientoContableRepositorio>();
        servicios.TryAddScoped<IArqueoCajaRepositorio, ArqueoCajaRepositorio>();
        servicios.TryAddScoped<ICuadreAuxiliaresRepositorio, CuadreAuxiliaresRepositorio>();
        servicios.TryAddScoped<IEjercicioRepositorio, EjercicioRepositorio>();
        servicios.TryAddScoped<ICierreEjercicioRepositorio, CierreEjercicioRepositorio>();
        servicios.TryAddScoped<IPeriodoContableRepositorio, PeriodoContableRepositorio>();
        servicios.TryAddScoped<ISaldoContableRepositorio, SaldoContableRepositorio>();
        servicios.TryAddScoped<ICorteCuentaAhorroRepositorio, CorteCuentaAhorroRepositorio>();
        servicios.TryAddScoped<IRolPagosRepositorio, RolPagosRepositorio>();
        servicios.TryAddScoped<IPresupuestoRepositorio, PresupuestoRepositorio>();
        servicios.TryAddScoped<ISocioRepositorio, SocioRepositorio>();
        servicios.TryAddScoped<ICuentaAhorroRepositorio, CuentaAhorroRepositorio>();
        servicios.TryAddScoped<IAsientoContableRepositorio, AsientoContableRepositorio>();
        servicios.TryAddScoped<ITransaccionRepositorio, TransaccionRepositorio>();
        servicios.TryAddScoped<IParametrosVigentes, ParametrosVigentes>();
        servicios.TryAddScoped<ILimitesNormativosRepositorio, LimitesNormativosRepositorio>();
        servicios.TryAddScoped<ISesionUsuarioRepositorio, SesionUsuarioRepositorio>();
        servicios.TryAddScoped<UsuarioRepositorio>();
        servicios.TryAddScoped<IUsuarioAccesoRepositorio>(sp => sp.GetRequiredService<UsuarioRepositorio>());
        servicios.TryAddScoped<Contabilizar>();
        servicios.TryAddScoped<VerificarLimites>();
        servicios.TryAddSingleton<IRespaldoBase, RespaldoBase>();
        servicios.AddScoped<ServicioRegistrarAsientoManual>();
        servicios.AddScoped<ServicioCorregirAsiento>();
        servicios.AddScoped<ServicioCuadrarAuxiliaresConLaContabilidad>();
        servicios.AddSingleton(new DirectorioRespaldos(configuracion["Datos:DirectorioRespaldos"]));
        servicios.AddScoped<ServicioCerrarPeriodoContable>();
        servicios.AddScoped<ServicioCerrarEjercicioYAbrirElSiguiente>();
        servicios.AddScoped<ServicioLiquidarRolDePagos>();
        servicios.AddScoped<ServicioElaborarPresupuestoYSeguirEjecucion>();
        servicios.AddScoped<ServicioRegistrarNotaDeDebitoODeCredito>();
    }

    public void MapearEndpoints(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGrpcService<ContabilidadYCierreGrpc>().RequireRateLimiting(ServidorGrpc.PoliticaTasaCriticos);
}
