using Microsoft.Extensions.DependencyInjection.Extensions;
using SICAFIN.Aplicacion.AuditoriaInterna;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos.AuditoriaInterna;
using SICAFIN.Aplicacion.Puertos.Catalogos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Repositorios.AuditoriaInterna;
using SICAFIN.Infraestructura.Datos.Repositorios.Catalogos;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.AuditoriaInterna;

/// <summary>
/// Registro modular de dependencias y endpoint gRPC para control y auditoría interna
/// (y;
/// descubierto automáticamente por <see cref="RegistroServicios"/>).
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
        servicios.TryAddScoped<IEventoBitacoraRepositorio, EventoBitacoraRepositorio>();
        servicios.TryAddScoped<ISelloBitacoraRepositorio, SelloBitacoraRepositorio>();

        servicios.TryAddScoped<EjecutorConsultaAutorizada>();
        servicios.AddScoped<IListarAuditoriaRepositorio, ListadoAuditoriaRepositorio>();
        servicios.AddScoped<ServicioListarAuditoria>();
        servicios.AddScoped<IAuditoriaInternaRepositorio, AuditoriaInternaRepositorio>();
        servicios.AddScoped<IPlanAccionAuditoriaRepositorio, PlanAccionAuditoriaRepositorio>();
        servicios.AddScoped<IVerificacionBitacoraYDocumentosRepositorio, VerificacionBitacoraYDocumentosRepositorio>();
        servicios.AddScoped<IRevisionCarteraRepositorio, RevisionCarteraRepositorio>();
        servicios.AddScoped<ServicioPlanificarYEjecutarAuditoria>();
        servicios.AddScoped<ServicioSeguirPlanDeAccion>();
        servicios.AddScoped<ServicioVerificarBitacoraYDocumentos>();
        servicios.AddScoped<ServicioRevisarCartera>();
    }

    /// <inheritdoc />
    public void MapearEndpoints(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        endpoints.MapGrpcService<AuditoriaInternaGrpc>()
            .RequireRateLimiting(ServidorGrpc.PoliticaTasaCriticos);
    }
}
