using Microsoft.Extensions.DependencyInjection.Extensions;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D13;
using SICAFIN.Aplicacion.D3;
using SICAFIN.Aplicacion.Puertos.Ahorro;
using SICAFIN.Aplicacion.Puertos.PersonasSociosYOrganos;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Aplicacion.Puertos.TiposCompartidos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Repositorios.Ahorro;
using SICAFIN.Infraestructura.Datos.Repositorios.PersonasSociosYOrganos;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Infraestructura.Datos.Repositorios.TiposCompartidos;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.D3;

/// <summary>
/// Registro modular de dependencias y endpoint gRPC para D3 Socios (<c>SCRUM-39</c>, <c>SCRUM-40</c>,
/// <c>SCRUM-41</c> y <c>SCRUM-42</c>, descubierto automáticamente por <see cref="RegistroServicios"/>).
/// </summary>
public sealed class ModuloSocios : IModuloServicio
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
        servicios.AddScoped<IArchivoDigitalRepositorio, ArchivoDigitalRepositorio>();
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
        servicios.AddScoped<IConsentimientoDatosRepositorio, ConsentimientoDatosRepositorio>();
        servicios.AddScoped<IPersonaRepositorio, PersonaRepositorio>();
        servicios.AddScoped<ISocioRepositorio, SocioRepositorio>();
        servicios.AddScoped<ILiquidacionHaberesRepositorio, LiquidacionHaberesRepositorio>();
        servicios.AddScoped<IEmpleadoRepositorio, EmpleadoRepositorio>();
        servicios.AddScoped<IProveedorRepositorio, ProveedorRepositorio>();
        servicios.AddScoped<ICuentaAhorroRepositorio, CuentaAhorroRepositorio>();
        servicios.AddScoped<IBloqueoAhorroRepositorio, BloqueoAhorroRepositorio>();
        servicios.AddScoped<ServicioRegistrarConsentimientoDeDatos>();
        servicios.AddScoped<ServicioRegistrarPersona>();
        servicios.AddScoped<ServicioAdmitirSocio>();
        servicios.AddScoped<ServicioAbrirCuentaDeAhorro>();
        servicios.AddScoped<ServicioDarDeBajaSocio>();
        servicios.AddScoped<ServicioLiquidarHaberes>();
        servicios.AddScoped<ServicioRegistrarEmpleadoOProveedor>();
        servicios.AddScoped<ServicioAplicarOrdenJudicialACuenta>();
    }

    /// <inheritdoc />
    public void MapearEndpoints(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        endpoints.MapGrpcService<SociosGrpc>()
            .RequireRateLimiting(ServidorGrpc.PoliticaTasaCriticos);
    }
}
