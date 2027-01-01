using Microsoft.Extensions.DependencyInjection.Extensions;
using SICAFIN.Aplicacion.Cobranza;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.PrevencionLavado;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Ahorro;
using SICAFIN.Aplicacion.Puertos.CajaOperativa;
using SICAFIN.Aplicacion.Puertos.Cobranza;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Credito;
using SICAFIN.Aplicacion.Puertos.PrevencionLavado;
using SICAFIN.Aplicacion.Puertos.Regulacion;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Repositorios.Ahorro;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaOperativa;
using SICAFIN.Infraestructura.Datos.Repositorios.Cobranza;
using SICAFIN.Infraestructura.Datos.Repositorios.Contabilidad;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.Credito;
using SICAFIN.Infraestructura.Datos.Repositorios.PrevencionLavado;
using SICAFIN.Infraestructura.Datos.Repositorios.Regulacion;
using SICAFIN.Infraestructura.Datos.Repositorios.Socios;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.Cobranza;

/// <summary>
/// Registro modular de dependencias y endpoint gRPC para cartera, cobranza y garantías
/// (descubierto automáticamente por <see cref="RegistroServicios"/>).
/// </summary>
public sealed class ModuloCobranzaYGarantias : IModuloServicio
{
    /// <inheritdoc />
    public void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        ArgumentNullException.ThrowIfNull(configuracion);

        servicios.TryAddScoped<EjecutorComandoIdempotente>();
        servicios.TryAddScoped<UsuarioRepositorio>();
        servicios.TryAddScoped<IUsuarioAccesoRepositorio>(sp => sp.GetRequiredService<UsuarioRepositorio>());
        servicios.TryAddScoped<ISesionUsuarioRepositorio, SesionUsuarioRepositorio>();
        servicios.TryAddScoped<EjecutorConsultaAutorizada>();
        servicios.TryAddScoped<ICapacidadInstitucionalRepositorio, CapacidadInstitucionalRepositorio>();
        servicios.TryAddScoped<EvaluadorCapacidadInstitucional>();
        servicios.TryAddScoped<ICreditoRepositorio, CreditoRepositorio>();
        servicios.TryAddScoped<ICuentaAhorroRepositorio, CuentaAhorroRepositorio>();
        servicios.TryAddScoped<IBloqueoAhorroRepositorio, BloqueoAhorroRepositorio>();
        servicios.TryAddScoped<IMedidaAlivioRepositorio, MedidaAlivioRepositorio>();
        servicios.TryAddScoped<IPagoCreditoRepositorio, PagoCreditoRepositorio>();
        servicios.TryAddScoped<ITurnoCajaRepositorio, TurnoCajaRepositorio>();
        servicios.TryAddScoped<ISocioRepositorio, SocioRepositorio>();
        servicios.TryAddScoped<IAsientoContableRepositorio, AsientoContableRepositorio>();
        servicios.TryAddScoped<ITransaccionRepositorio, TransaccionRepositorio>();
        servicios.TryAddScoped<IParametrosVigentes, ParametrosVigentes>();
        servicios.TryAddScoped<IControlLavadoRepositorio, ControlLavadoRepositorio>();
        servicios.TryAddScoped<IAlertaLavadoRepositorio, AlertaLavadoRepositorio>();
        servicios.TryAddScoped<IFormularioLicitudRepositorio, FormularioLicitudRepositorio>();
        servicios.TryAddScoped<Contabilizar>();
        servicios.TryAddScoped<ServicioControlLavadoEnEfectivo>();
        servicios.AddScoped<IGarantiaCreditoRepositorio, GarantiaCreditoRepositorio>();
        servicios.AddScoped<ICobranzaRepositorio, CobranzaRepositorio>();
        servicios.AddScoped<ServicioRegistrarGarantia>();
        servicios.AddScoped<ServicioGestionarCobranza>();
        servicios.AddScoped<IListarCreditosEnMoraRepositorio, ListarCreditosEnMoraRepositorio>();
        servicios.AddScoped<ServicioListarCreditosEnMora>();
        servicios.AddScoped<ServicioPrecancelarCredito>();
    }

    /// <inheritdoc />
    public void MapearEndpoints(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        endpoints.MapGrpcService<CobranzaYGarantiasGrpc>()
            .RequireRateLimiting(ServidorGrpc.PoliticaTasaCriticos);
    }
}
