using Microsoft.Extensions.DependencyInjection.Extensions;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D9;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Aplicacion.Puertos.TesoreriaEInversiones;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Infraestructura.Datos.Repositorios.TesoreriaEInversiones;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.D9;

/// <summary>
/// Registro modular de dependencias y endpoint gRPC para D9 Tesorería e inversiones
/// (<c>SCRUM-98 / CU-D9.1</c>; descubierto automáticamente por <see cref="RegistroServicios"/>).
/// </summary>
public sealed class ModuloTesoreriaEInversiones : IModuloServicio
{
    /// <inheritdoc />
    public void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        ArgumentNullException.ThrowIfNull(configuracion);

        servicios.TryAddScoped<EjecutorComandoIdempotente>();
        servicios.TryAddScoped<ISesionUsuarioRepositorio, SesionUsuarioRepositorio>();
        servicios.AddScoped<IEntidadSfnRepositorio, EntidadSfnRepositorio>();
        servicios.AddScoped<ICuentaInstitucionalRepositorio, CuentaInstitucionalRepositorio>();
        servicios.AddScoped<IInversionRepositorio, InversionRepositorio>();
        servicios.AddScoped<ServicioConciliarCuentaBancaria>();
        servicios.AddScoped<ServicioRegistrarInversion>();
        servicios.AddScoped<ServicioRegistrarOrdenDePago>();
        servicios.AddScoped<ServicioRegistrarOrdenDeIngreso>();
    }

    /// <inheritdoc />
    public void MapearEndpoints(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        endpoints.MapGrpcService<TesoreriaEInversionesGrpc>()
            .RequireRateLimiting(ServidorGrpc.PoliticaTasaCriticos);
    }
}
