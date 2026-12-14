using Microsoft.Extensions.DependencyInjection.Extensions;
using SICAFIN.Aplicacion.CajaOperativa;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Ahorro;
using SICAFIN.Aplicacion.Puertos.Aportaciones;
using SICAFIN.Aplicacion.Puertos.CajaOperativa;
using SICAFIN.Aplicacion.Puertos.Catalogos;
using SICAFIN.Aplicacion.Puertos.Credito;
using SICAFIN.Aplicacion.Puertos.Regulacion;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Repositorios.Ahorro;
using SICAFIN.Infraestructura.Datos.Repositorios.Aportaciones;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaOperativa;
using SICAFIN.Infraestructura.Datos.Repositorios.Catalogos;
using SICAFIN.Infraestructura.Datos.Repositorios.Credito;
using SICAFIN.Infraestructura.Datos.Repositorios.Regulacion;
using SICAFIN.Infraestructura.Datos.Repositorios.Socios;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.CajaOperativa;

/// <summary>Registra los casos de uso de ventanilla del módulo.</summary>
public sealed class ModuloVentanilla : IModuloServicio
{
    /// <inheritdoc />
    public void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        ArgumentNullException.ThrowIfNull(configuracion);

        servicios.TryAddScoped<EjecutorComandoIdempotente>();
        servicios.TryAddScoped<IInstitucionRepositorio, InstitucionRepositorio>();
        servicios.TryAddScoped<IArchivoDigitalRepositorio, ArchivoDigitalRepositorio>();
        servicios.TryAddScoped<IParametrosVigentes, ParametrosVigentes>();
        servicios.TryAddSingleton(TimeProvider.System);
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

        servicios.TryAddScoped<ICuentaAhorroRepositorio, CuentaAhorroRepositorio>();
        servicios.TryAddScoped<ICuentaAportacionRepositorio, CuentaAportacionRepositorio>();
        servicios.TryAddScoped<ISocioRepositorio, SocioRepositorio>();
        servicios.TryAddScoped<ICajaRepositorio, CajaRepositorio>();
        servicios.AddScoped<ITurnoCajaRepositorio, TurnoCajaRepositorio>();
        servicios.AddScoped<IArqueoCajaRepositorio, ArqueoCajaRepositorio>();
        servicios.TryAddScoped<ICobroCargoSocioRepositorio, CobroCargoSocioRepositorio>();
        servicios.TryAddScoped<IMovimientoBovedaRepositorio, MovimientoBovedaRepositorio>();
        servicios.TryAddScoped<ICreditoRepositorio, CreditoRepositorio>();
        servicios.TryAddScoped<IPagoCreditoRepositorio, PagoCreditoRepositorio>();
        servicios.AddScoped<ServicioAbrirTurno>();
        servicios.AddScoped<ServicioCerrarTurnoConArqueo>();
        servicios.AddScoped<ServicioDepositarAhorro>();
        servicios.AddScoped<ServicioRetirarAhorro>();
        servicios.AddScoped<ServicioCobrarCargoDelSocio>();
        servicios.AddScoped<ServicioCobrarCuotaDeCredito>();
        servicios.AddScoped<ServicioMoverEfectivoConLaBoveda>();
        servicios.AddScoped<ServicioTransferirEntreCuentas>();
    }

    /// <inheritdoc />
    public void MapearEndpoints(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        endpoints.MapGrpcService<VentanillaGrpc>()
            .RequireRateLimiting(ServidorGrpc.PoliticaTasaCriticos);
    }
}
