using Microsoft.Extensions.DependencyInjection.Extensions;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D15;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Aplicacion.Puertos.TiposCompartidos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Infraestructura.Datos.Repositorios.TiposCompartidos;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.D15;

/// <summary>
/// Registro modular de dependencias y endpoint gRPC para D15 Procesos programados
/// (<c>CU-D15.7</c>, <c>SCRUM-61</c>; descubierto automáticamente por <see cref="RegistroServicios"/>).
/// </summary>
public sealed class ModuloProcesosProgramados : IModuloServicio
{
    /// <inheritdoc />
    public void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        ArgumentNullException.ThrowIfNull(configuracion);

        servicios.TryAddScoped<EjecutorComandoIdempotente>();
        servicios.TryAddScoped<ISesionUsuarioRepositorio, SesionUsuarioRepositorio>();
        servicios.TryAddScoped<IArchivoDigitalRepositorio, ArchivoDigitalRepositorio>();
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

        servicios.AddScoped<IEventoBitacoraRepositorio, EventoBitacoraRepositorio>();
        servicios.AddScoped<ISelloBitacoraRepositorio, SelloBitacoraRepositorio>();
        servicios.AddScoped<ServicioSellarBitacora>();
    }

    /// <inheritdoc />
    public void MapearEndpoints(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        endpoints.MapGrpcService<ProcesosProgramadosGrpc>()
            .RequireRateLimiting(ServidorGrpc.PoliticaTasaCriticos);
    }
}
