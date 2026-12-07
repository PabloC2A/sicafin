using Microsoft.Extensions.DependencyInjection.Extensions;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D14;
using SICAFIN.Aplicacion.Puertos.AuditoriaInterna;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Aplicacion.Puertos.TiposCompartidos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Repositorios.AuditoriaInterna;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Infraestructura.Datos.Repositorios.TiposCompartidos;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.D14;

/// <summary>
/// Registro modular de dependencias y endpoint gRPC para D14 Control y auditoría
/// (<c>SCRUM-119 / CU-D14.1</c>, <c>SCRUM-120 / CU-D14.2</c>, <c>SCRUM-121 / CU-D14.3</c> y <c>SCRUM-118 / CU-D14.4</c>;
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
        servicios.TryAddSingleton<IAlmacenArchivoDigital>(sp =>
        {
            var directorioConfigurado = configuracion["AlmacenArchivos:Directorio"];
            if (!string.IsNullOrWhiteSpace(directorioConfigurado))
            {
                return new AlmacenArchivoDigitalLocal(directorioConfigurado);
            }

            var rutaBase = configuracion["Datos:RutaBase"]
                ?? Environment.GetEnvironmentVariable("SICAFIN_RUTA_BD")
                ?? sp.GetService<FabricaConexiones>()?.Opciones.RutaBase;

            var carpetaBase = string.IsNullOrWhiteSpace(rutaBase)
                ? AppContext.BaseDirectory
                : Path.GetDirectoryName(Path.GetFullPath(rutaBase)) ?? AppContext.BaseDirectory;

            return new AlmacenArchivoDigitalLocal(Path.Combine(carpetaBase, "archivos_digitales"));
        });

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
