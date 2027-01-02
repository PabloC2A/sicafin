using Microsoft.Extensions.DependencyInjection.Extensions;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.RiesgoCrediticio;
using SICAFIN.Aplicacion.RiesgoCrediticio;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaOperativa;
using SICAFIN.Infraestructura.Datos.Repositorios.Contabilidad;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.RiesgoCrediticio;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.RiesgoCrediticio;

/// <summary>
/// Registro modular de dependencias y endpoint gRPC para riesgo crediticio y provisiones
///
/// descubierto automáticamente por <see cref="RegistroServicios"/>).
/// </summary>
public sealed class ModuloRiesgoYProvisiones : IModuloServicio
{
    /// <inheritdoc />
    public void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        ArgumentNullException.ThrowIfNull(configuracion);

        servicios.TryAddScoped<EjecutorComandoIdempotente>();
        servicios.TryAddScoped<ISesionUsuarioRepositorio, SesionUsuarioRepositorio>();
        servicios.TryAddScoped<EjecutorConsultaAutorizada>();
        servicios.TryAddScoped<IAsientoContableRepositorio, AsientoContableRepositorio>();
        servicios.TryAddScoped<ITransaccionRepositorio, TransaccionRepositorio>();
        servicios.TryAddScoped<Contabilizar>();

        servicios.AddScoped<IRiesgoYProvisionesRepositorio, RiesgoYProvisionesRepositorio>();
        servicios.AddScoped<ServicioCalificarYProvisionarCartera>();
        servicios.AddScoped<ServicioCalificarOtrosActivosDeRiesgo>();
        servicios.AddScoped<ServicioElaborarInformeDeCalificacion>();
        servicios.AddScoped<IListarInformesCalificacionRepositorio, ListarInformesCalificacionRepositorio>();
        servicios.AddScoped<ServicioListarInformesCalificacion>();
        servicios.AddScoped<ServicioCastigarCredito>();
        servicios.AddScoped<ServicioRecuperarCreditoCastigado>();
    }

    /// <inheritdoc />
    public void MapearEndpoints(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        endpoints.MapGrpcService<RiesgoYProvisionesGrpc>()
            .RequireRateLimiting(ServidorGrpc.PoliticaTasaCriticos);
    }
}
