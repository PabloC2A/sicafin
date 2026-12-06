using Microsoft.Extensions.DependencyInjection.Extensions;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D13;
using SICAFIN.Aplicacion.D4;
using SICAFIN.Aplicacion.Puertos.Gobierno;
using SICAFIN.Aplicacion.Puertos.PrevencionDeLavado;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Aplicacion.Puertos.TiposCompartidos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Repositorios.Gobierno;
using SICAFIN.Infraestructura.Datos.Repositorios.PersonasSociosYOrganos;
using SICAFIN.Infraestructura.Datos.Repositorios.PrevencionDeLavado;
using SICAFIN.Infraestructura.Datos.Repositorios.RegulacionYLimites;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Infraestructura.Datos.Repositorios.TiposCompartidos;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.D4;

/// <summary>
/// Registro modular de dependencias y endpoint gRPC para D4 Gobierno (<c>SCRUM-43</c>, <c>SCRUM-107</c>, <c>SCRUM-106</c>;
/// descubierto automáticamente por <see cref="RegistroServicios"/>).
/// </summary>
public sealed class ModuloGobierno : IModuloServicio
{
    /// <inheritdoc />
    public void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        ArgumentNullException.ThrowIfNull(configuracion);

        servicios.TryAddScoped<EjecutorComandoIdempotente>();
        servicios.TryAddScoped<IArchivoDigitalRepositorio, ArchivoDigitalRepositorio>();
        servicios.TryAddScoped<IContraparteRepositorio, ContraparteRepositorio>();
        servicios.TryAddScoped<IUsuarioAccesoRepositorio, UsuarioRepositorio>();
        servicios.TryAddScoped<ISesionUsuarioRepositorio, SesionUsuarioRepositorio>();
        servicios.TryAddScoped<ISocioRepositorio, SocioRepositorio>();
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

        servicios.AddScoped<IOrganoRepositorio, OrganoRepositorio>();
        servicios.AddScoped<ISesionRepositorio, SesionRepositorio>();
        servicios.AddScoped<IConceptoCargoRepositorio, ConceptoCargoRepositorio>();
        servicios.AddScoped<ICargoSocioRepositorio, CargoSocioRepositorio>();
        servicios.AddScoped<IGrupoCajaRepositorio, GrupoCajaRepositorio>();
        servicios.AddScoped<IVerificacionRequisitoRepositorio, VerificacionRequisitoRepositorio>();
        servicios.AddScoped<IDignatarioRepositorio, DignatarioRepositorio>();
        servicios.AddScoped<IOficialCumplimientoRepositorio, OficialCumplimientoRepositorio>();
        servicios.AddScoped<IMultaSocioRepositorio, MultaSocioRepositorio>();
        servicios.AddScoped<ServicioRegistrarSesionYResoluciones>();
        servicios.AddScoped<ServicioVerificarRequisitosDelCargo>();
        servicios.AddScoped<ServicioPosesionarDignatario>();
        servicios.AddScoped<ServicioMultarSocio>();
    }

    /// <inheritdoc />
    public void MapearEndpoints(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        endpoints.MapGrpcService<GobiernoGrpc>()
            .RequireRateLimiting(ServidorGrpc.PoliticaTasaCriticos);
    }
}
