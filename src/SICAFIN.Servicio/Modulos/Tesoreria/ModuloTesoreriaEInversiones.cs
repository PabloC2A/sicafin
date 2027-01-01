using Microsoft.Extensions.DependencyInjection.Extensions;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Tesoreria;
using SICAFIN.Aplicacion.Tesoreria;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.Tesoreria;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.Tesoreria;

/// <summary>
/// Registro modular de dependencias y endpoint gRPC para tesorería e inversiones
/// (descubierto automáticamente por <see cref="RegistroServicios"/>).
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
        servicios.TryAddScoped<UsuarioRepositorio>();
        servicios.TryAddScoped<IUsuarioAccesoRepositorio>(sp => sp.GetRequiredService<UsuarioRepositorio>());
        servicios.AddScoped<IListadoTesoreriaRepositorio, ListadoTesoreriaRepositorio>();
        servicios.AddScoped<ServicioListarTesoreria>();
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
