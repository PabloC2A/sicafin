using Microsoft.Extensions.DependencyInjection.Extensions;
using SICAFIN.Aplicacion.Aportaciones;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Fondos;
using SICAFIN.Aplicacion.Puertos.Ahorro;
using SICAFIN.Aplicacion.Puertos.Aportaciones;
using SICAFIN.Aplicacion.Puertos.CajaOperativa;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Fondos;
using SICAFIN.Aplicacion.Puertos.Recaudacion;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Aplicacion.Recaudacion;
using SICAFIN.Infraestructura.Datos.Repositorios.Ahorro;
using SICAFIN.Infraestructura.Datos.Repositorios.Aportaciones;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaOperativa;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.Fondos;
using SICAFIN.Infraestructura.Datos.Repositorios.Recaudacion;
using SICAFIN.Infraestructura.Datos.Repositorios.Socios;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.Aportaciones;

/// <summary>
/// Registro modular de dependencias y endpoint gRPC para Aportaciones Patrimoniales,
/// Fondos Institucionales y Recaudación Compuesta (descubierto automáticamente por <see cref="RegistroServicios"/>).
/// </summary>
public sealed class ModuloAportacionesYFondos : IModuloServicio
{
    public void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        ArgumentNullException.ThrowIfNull(configuracion);

        servicios.TryAddScoped<ISesionUsuarioRepositorio, SesionUsuarioRepositorio>();
        servicios.TryAddScoped<ISocioRepositorio, SocioRepositorio>();
        servicios.TryAddScoped<ICuentaAhorroRepositorio, CuentaAhorroRepositorio>();
        servicios.TryAddScoped<ICuentaAportacionRepositorio, CuentaAportacionRepositorio>();
        servicios.TryAddScoped<IFondoInstitucionalRepositorio, FondoInstitucionalRepositorio>();
        servicios.TryAddScoped<IRecaudacionCompuestaRepositorio, RecaudacionCompuestaRepositorio>();
        servicios.TryAddScoped<ITransaccionRepositorio, TransaccionRepositorio>();
        servicios.TryAddScoped<ITurnoCajaRepositorio, TurnoCajaRepositorio>();

        servicios.AddScoped<ServicioAportacionesPatrimoniales>();
        servicios.AddScoped<ServicioFondosInstitucionales>();
        servicios.AddScoped<ServicioRecaudacionCompuesta>();
    }

    public void MapearEndpoints(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        endpoints.MapGrpcService<AportacionesYFondosGrpc>()
            .RequireRateLimiting(ServidorGrpc.PoliticaTasaCriticos);
    }
}
