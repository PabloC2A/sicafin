using Microsoft.Extensions.DependencyInjection.Extensions;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D14;
using SICAFIN.Aplicacion.Puertos.AuditoriaInterna;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Infraestructura.Datos.Repositorios.AuditoriaInterna;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.D14;

/// <summary>
/// Registro modular de dependencias y endpoint gRPC para D14 Control y auditoría
/// (<c>SCRUM-119 / CU-D14.1</c> y <c>SCRUM-120 / CU-D14.2</c>; descubierto automáticamente por <see cref="RegistroServicios"/>).
/// </summary>
public sealed class ModuloAuditoriaInterna : IModuloServicio
{
    /// <inheritdoc />
    public void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        ArgumentNullException.ThrowIfNull(configuracion);

        servicios.TryAddScoped<EjecutorComandoIdempotente>();
        servicios.TryAddScoped<ISesionUsuarioRepositorio, SesionUsuarioRepositorio>();
        servicios.AddScoped<IAuditoriaInternaRepositorio, AuditoriaInternaRepositorio>();
        servicios.AddScoped<IPlanAccionAuditoriaRepositorio, PlanAccionAuditoriaRepositorio>();
        servicios.AddScoped<ServicioPlanificarYEjecutarAuditoria>();
        servicios.AddScoped<ServicioSeguirPlanDeAccion>();
    }

    /// <inheritdoc />
    public void MapearEndpoints(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        endpoints.MapGrpcService<AuditoriaInternaGrpc>()
            .RequireRateLimiting(ServidorGrpc.PoliticaTasaCriticos);
    }
}
