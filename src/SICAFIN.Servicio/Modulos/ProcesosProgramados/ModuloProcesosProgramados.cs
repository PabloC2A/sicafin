using Microsoft.Extensions.DependencyInjection.Extensions;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Gobierno;
using SICAFIN.Aplicacion.ProcesosProgramados;
using SICAFIN.Aplicacion.Puertos.Catalogos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.PrevencionLavado;
using SICAFIN.Aplicacion.Puertos.ProcesosProgramados;
using SICAFIN.Aplicacion.Puertos.Regulacion;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Procesos;
using SICAFIN.Infraestructura.Datos.Repositorios.Catalogos;
using SICAFIN.Infraestructura.Datos.Repositorios.Contabilidad;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.PrevencionLavado;
using SICAFIN.Infraestructura.Datos.Repositorios.ProcesosProgramados;
using SICAFIN.Infraestructura.Datos.Repositorios.Regulacion;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.ProcesosProgramados;

/// <summary>
/// Registro modular de dependencias y endpoint gRPC para D15 Procesos programados
/// (<c>CU-D15.5</c>.. <c>CU-D15.8</c>; descubierto automáticamente por <see cref="RegistroServicios"/>).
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
        servicios.TryAddScoped<IAlertaLavadoRepositorio, AlertaLavadoRepositorio>();
        servicios.TryAddScoped<IGrupoCajaRepositorio, GrupoCajaRepositorio>();
        servicios.TryAddScoped<IAlertaCumplimientoRepositorio, AlertaCumplimientoRepositorio>();
        servicios.TryAddScoped<IProcesosProgramadosRepositorio, ProcesosProgramadosRepositorio>();
        servicios.TryAddScoped<IProcesosFinancierosRepositorio, ProcesosFinancierosRepositorio>();
        servicios.TryAddScoped<IRegistroEjecuciones, RegistroEjecuciones>();
        servicios.TryAddScoped<PlanificadorProcesos>();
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
        servicios.AddScoped<ServicioMarcarCuentasInactivas>();
        servicios.AddScoped<ServicioReclasificarGrupoDeLaCaja>();
        servicios.AddScoped<ServicioEvaluarReglasDeCumplimiento>();
        servicios.TryAddScoped<IAsientoContableRepositorio, AsientoContableRepositorio>();
        servicios.TryAddScoped<IOrquestadorCicloProcesosProgramados, OrquestadorCicloProcesosProgramados>();
        servicios.AddHostedService<ServicioSegundoPlanoProcesos>();
        servicios.AddScoped<ServicioDevengarInteresDiario>();
        servicios.AddScoped<ServicioCapitalizarIntereses>();
        servicios.AddScoped<ServicioGenerarMoraYDebitarCuotasVencidas>();
    }

    /// <inheritdoc />
    public void MapearEndpoints(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        endpoints.MapGrpcService<ProcesosProgramadosGrpc>()
            .RequireRateLimiting(ServidorGrpc.PoliticaTasaCriticos);
    }
}
