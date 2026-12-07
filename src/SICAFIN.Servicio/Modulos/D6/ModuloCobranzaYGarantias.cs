using Microsoft.Extensions.DependencyInjection.Extensions;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D11;
using SICAFIN.Aplicacion.D13;
using SICAFIN.Aplicacion.D6;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Ahorro;
using SICAFIN.Aplicacion.Puertos.CajaYTesoreria;
using SICAFIN.Aplicacion.Puertos.Cobranza;
using SICAFIN.Aplicacion.Puertos.CobranzaYGarantias;
using SICAFIN.Aplicacion.Puertos.Credito;
using SICAFIN.Aplicacion.Puertos.NormasYParametros;
using SICAFIN.Aplicacion.Puertos.PrevencionDeLavado;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Repositorios.Ahorro;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaYTesoreria;
using SICAFIN.Infraestructura.Datos.Repositorios.Cobranza;
using SICAFIN.Infraestructura.Datos.Repositorios.ContabilidadYNomina;
using SICAFIN.Infraestructura.Datos.Repositorios.Credito;
using SICAFIN.Infraestructura.Datos.Repositorios.CreditoYCobranza;
using SICAFIN.Infraestructura.Datos.Repositorios.PersonasSociosYOrganos;
using SICAFIN.Infraestructura.Datos.Repositorios.PrevencionDeLavado;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.D6;

/// <summary>
/// Registro modular de dependencias y endpoint gRPC para D6 Cartera, cobranza y garantías
/// (<c>SCRUM-71</c>, <c>SCRUM-94</c>, <c>SCRUM-95</c>; descubierto automáticamente por <see cref="RegistroServicios"/>).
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
