using Microsoft.Extensions.DependencyInjection.Extensions;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D1;
using SICAFIN.Aplicacion.Puertos.CajaYTesoreria;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaYTesoreria;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.D1;

/// <summary>Registra el caso de uso de apertura de turno del módulo D1.</summary>
public sealed class ModuloVentanilla : IModuloServicio
{
    /// <inheritdoc />
    public void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        ArgumentNullException.ThrowIfNull(configuracion);

        servicios.TryAddScoped<EjecutorComandoIdempotente>();
        servicios.AddScoped<ITurnoCajaRepositorio, TurnoCajaRepositorio>();
        servicios.AddScoped<ServicioAbrirTurno>();
    }

    /// <inheritdoc />
    public void MapearEndpoints(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        endpoints.MapGrpcService<VentanillaGrpc>();
    }
}
