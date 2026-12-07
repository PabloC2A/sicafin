using Microsoft.Extensions.DependencyInjection.Extensions;
using SICAFIN.Aplicacion.D16;
using SICAFIN.Aplicacion.Puertos.OperacionTecnica;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Infraestructura.Datos.Repositorios.OperacionTecnica;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.D16;

/// <summary>
/// Registro modular de dependencias y endpoint gRPC para D16 Operación técnica (<c>SCRUM-140</c>;
/// descubierto automáticamente por <see cref="RegistroServicios"/>).
/// </summary>
public sealed class ModuloOperacionTecnica : IModuloServicio
{
    /// <inheritdoc />
    public void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        ArgumentNullException.ThrowIfNull(configuracion);

        servicios.TryAddScoped<ISesionUsuarioRepositorio, SesionUsuarioRepositorio>();
        servicios.TryAddScoped<IOperacionTecnicaRepositorio, OperacionTecnicaRepositorio>();
        servicios.AddScoped<ServicioActualizarVersionYMigrarLaBase>();
    }

    /// <inheritdoc />
    public void MapearEndpoints(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        endpoints.MapGrpcService<OperacionTecnicaGrpc>()
            .RequireRateLimiting(ServidorGrpc.PoliticaTasaCriticos);
    }
}
