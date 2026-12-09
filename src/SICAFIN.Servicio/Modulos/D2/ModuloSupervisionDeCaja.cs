using Microsoft.Extensions.DependencyInjection.Extensions;
using SICAFIN.Aplicacion.Aprobaciones;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.CajaOperativa;
using SICAFIN.Aplicacion.Puertos.Catalogos;
using SICAFIN.Aplicacion.Puertos.Contabilidad;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Supervision;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaYTesoreria;
using SICAFIN.Infraestructura.Datos.Repositorios.ContabilidadYNomina;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Infraestructura.Datos.Repositorios.Supervision;
using SICAFIN.Infraestructura.Datos.Repositorios.TiposCompartidos;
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
        servicios.TryAddScoped<EjecutorComandoIdempotente>();
        servicios.TryAddSingleton(TimeProvider.System);
        servicios.TryAddScoped<ISesionUsuarioRepositorio, SesionUsuarioRepositorio>();
        servicios.TryAddScoped<ITurnoCajaRepositorio, TurnoCajaRepositorio>();
        servicios.TryAddScoped<IArqueoCajaRepositorio, ArqueoCajaRepositorio>();
        servicios.TryAddScoped<IArchivoDigitalRepositorio, ArchivoDigitalRepositorio>();
        servicios.TryAddScoped<IAsientoContableRepositorio, AsientoContableRepositorio>();
        servicios.TryAddScoped<IAsientoCorreccionRepositorio, AsientoContableRepositorio>();
        servicios.TryAddScoped<ITransaccionRepositorio, TransaccionRepositorio>();
        servicios.TryAddScoped<IReversoOperacionRepositorio, ReversoOperacionRepositorio>();
        servicios.TryAddScoped<Contabilizar>();
        servicios.TryAddScoped<CompensarReverso>();
        servicios.AddScoped<ISolicitudAprobacionRepositorio, SolicitudAprobacionRepositorio>();
        servicios.AddScoped<ServicioAprobarOperacionConDobleFirma>();
        servicios.AddScoped<ServicioHacerArqueoSorpresivo>();
        servicios.AddScoped<ServicioRevertirTransaccion>();
        servicios.AddScoped<ServicioAnularDesembolso>();
    }

    /// <inheritdoc />
    public void MapearEndpoints(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        endpoints.MapGrpcService<SupervisionDeCajaGrpc>().RequireRateLimiting(ServidorGrpc.PoliticaTasaCriticos);
    }
}
