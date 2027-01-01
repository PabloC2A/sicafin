using Microsoft.Extensions.DependencyInjection.Extensions;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Contabilidad;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Ahorro;
using SICAFIN.Aplicacion.Puertos.CajaOperativa;
using SICAFIN.Aplicacion.Puertos.Contabilidad;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Regulacion;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Repositorios.Ahorro;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaOperativa;
using SICAFIN.Infraestructura.Datos.Repositorios.Contabilidad;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.Regulacion;
using SICAFIN.Infraestructura.Datos.Repositorios.Socios;
using SICAFIN.Infraestructura.Operacion;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.Contabilidad;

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
        servicios.TryAddScoped<ICapacidadInstitucionalRepositorio, CapacidadInstitucionalRepositorio>();
        servicios.TryAddScoped<EvaluadorCapacidadInstitucional>();
        servicios.TryAddScoped<UsuarioRepositorio>();
        servicios.TryAddScoped<IUsuarioAccesoRepositorio>(sp => sp.GetRequiredService<UsuarioRepositorio>());
        servicios.TryAddScoped<Contabilizar>();
        servicios.TryAddScoped<VerificarLimites>();
        servicios.TryAddSingleton<IRespaldoBase, RespaldoBase>();
        servicios.TryAddScoped<EjecutorConsultaAutorizada>();
        servicios.AddScoped<IListarAsientosContablesRepositorio, ListarAsientosContablesRepositorio>();
        servicios.AddScoped<ServicioListarAsientosContables>();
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
