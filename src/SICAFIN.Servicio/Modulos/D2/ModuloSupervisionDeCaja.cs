using Microsoft.Extensions.DependencyInjection.Extensions;
using SICAFIN.Aplicacion.D2;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.D2;

/// <summary>Registro descubierto por IModuloServicio, sin modificar el host.</summary>
public sealed class ModuloSupervisionDeCaja : IModuloServicio
{
    /// <inheritdoc />
    public void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        ArgumentNullException.ThrowIfNull(configuracion);
        servicios.TryAddScoped<ISesionUsuarioRepositorio, SesionUsuarioRepositorio>();
        servicios.AddScoped<ISolicitudAprobacionRepositorio, SolicitudAprobacionRepositorio>();
        servicios.AddScoped<ServicioAprobarOperacionConDobleFirma>();
    }

    /// <inheritdoc />
    public void MapearEndpoints(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        endpoints.MapGrpcService<SupervisionDeCajaGrpc>().RequireRateLimiting(ServidorGrpc.PoliticaTasaCriticos);
    }
}
