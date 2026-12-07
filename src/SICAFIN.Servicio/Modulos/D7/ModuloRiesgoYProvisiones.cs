using Microsoft.Extensions.DependencyInjection.Extensions;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D7;
using SICAFIN.Aplicacion.Puertos.RiesgoYProvisiones;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaYTesoreria;
using SICAFIN.Infraestructura.Datos.Repositorios.ContabilidadYNomina;
using SICAFIN.Infraestructura.Datos.Repositorios.RiesgoYProvisiones;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.D7;

/// <summary>
/// Registro modular de dependencias y endpoint gRPC para D7 Riesgo y provisiones
/// (<c>SCRUM-97</c>, <c>SCRUM-99</c>, <c>SCRUM-100</c>, <c>SCRUM-101</c>;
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
        servicios.TryAddScoped<IAsientoContableRepositorio, AsientoContableRepositorio>();
        servicios.TryAddScoped<ITransaccionRepositorio, TransaccionRepositorio>();
        servicios.TryAddScoped<Contabilizar>();

        servicios.AddScoped<IRiesgoYProvisionesRepositorio, RiesgoYProvisionesRepositorio>();
        servicios.AddScoped<ServicioCalificarYProvisionarCartera>();
        servicios.AddScoped<ServicioCalificarOtrosActivosDeRiesgo>();
        servicios.AddScoped<ServicioElaborarInformeDeCalificacion>();
        servicios.AddScoped<ServicioCastigarCredito>();
    }

    /// <inheritdoc />
    public void MapearEndpoints(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        endpoints.MapGrpcService<RiesgoYProvisionesGrpc>()
            .RequireRateLimiting(ServidorGrpc.PoliticaTasaCriticos);
    }
}
