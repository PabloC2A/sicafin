using Microsoft.Extensions.DependencyInjection.Extensions;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D1;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Ahorro;
using SICAFIN.Aplicacion.Puertos.CajaYTesoreria;
using SICAFIN.Aplicacion.Puertos.Credito;
using SICAFIN.Aplicacion.Puertos.RegulacionYLimites;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Aplicacion.Puertos.TiposCompartidos;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Repositorios.Ahorro;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaYTesoreria;
using SICAFIN.Infraestructura.Datos.Repositorios.Credito;
using SICAFIN.Infraestructura.Datos.Repositorios.PersonasSociosYOrganos;
using SICAFIN.Infraestructura.Datos.Repositorios.RegulacionYLimites;
using SICAFIN.Infraestructura.Datos.Repositorios.TiposCompartidos;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.D1;

/// <summary>Registra los casos de uso de ventanilla del módulo D1 (<c>SCRUM-45</c>, <c>SCRUM-46</c>, <c>SCRUM-47</c>, <c>SCRUM-48</c>, <c>SCRUM-49</c>, <c>SCRUM-56</c>).</summary>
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
        endpoints.MapGrpcService<VentanillaGrpc>();
    }
}
