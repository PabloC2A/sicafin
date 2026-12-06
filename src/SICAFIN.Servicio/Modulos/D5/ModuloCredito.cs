using Microsoft.Extensions.DependencyInjection.Extensions;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D11;
using SICAFIN.Aplicacion.D13;
using SICAFIN.Aplicacion.D4;
using SICAFIN.Aplicacion.D5;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Ahorro;
using SICAFIN.Aplicacion.Puertos.CajaYTesoreria;
using SICAFIN.Aplicacion.Puertos.Credito;
using SICAFIN.Aplicacion.Puertos.NormasYParametros;
using SICAFIN.Aplicacion.Puertos.PrevencionDeLavado;
using SICAFIN.Aplicacion.Puertos.RegulacionYLimites;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Aplicacion.Puertos.TiposCompartidos;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Repositorios.Ahorro;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaYTesoreria;
using SICAFIN.Infraestructura.Datos.Repositorios.ContabilidadYNomina;
using SICAFIN.Infraestructura.Datos.Repositorios.Credito;
using SICAFIN.Infraestructura.Datos.Repositorios.OriginacionDeCredito;
using SICAFIN.Infraestructura.Datos.Repositorios.PersonasSociosYOrganos;
using SICAFIN.Infraestructura.Datos.Repositorios.PrevencionDeLavado;
using SICAFIN.Infraestructura.Datos.Repositorios.RegulacionYLimites;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Infraestructura.Datos.Repositorios.TiposCompartidos;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.D5;

/// <summary>
/// Registro modular de dependencias y endpoint gRPC para D5 Originación de crédito
/// (<c>SCRUM-68 / CU-D5.2</c>; descubierto automáticamente por <see cref="RegistroServicios"/>).
/// </summary>
public sealed class ModuloCredito : IModuloServicio
{
    /// <inheritdoc />
    public void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        ArgumentNullException.ThrowIfNull(configuracion);

        servicios.TryAddScoped<EjecutorComandoIdempotente>();
        servicios.TryAddScoped<UsuarioRepositorio>();
        servicios.TryAddScoped<IUsuarioAccesoRepositorio>(sp => sp.GetRequiredService<UsuarioRepositorio>());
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

        servicios.TryAddScoped<IProductoCreditoRepositorio, ProductoCreditoRepositorio>();
        servicios.TryAddScoped<ISegmentoCreditoRepositorio, SegmentoCreditoRepositorio>();
        servicios.TryAddScoped<IParametrosVigentes, ParametrosVigentes>();
        servicios.TryAddScoped<IManualCreditoRepositorio, ManualCreditoRepositorio>();
        servicios.TryAddScoped<ISesionRepositorio, SesionRepositorio>();
        servicios.AddScoped<ISolicitudCreditoRepositorio, SolicitudCreditoRepositorio>();
        servicios.AddScoped<ICreditoRepositorio, CreditoRepositorio>();
        servicios.AddScoped<IDesembolsoCreditoRepositorio, DesembolsoCreditoRepositorio>();
        servicios.TryAddScoped<ICuentaAhorroRepositorio, CuentaAhorroRepositorio>();
        servicios.TryAddScoped<IBloqueoAhorroRepositorio, BloqueoAhorroRepositorio>();
        servicios.TryAddScoped<ITurnoCajaRepositorio, TurnoCajaRepositorio>();
        servicios.TryAddScoped<IAsientoContableRepositorio, AsientoContableRepositorio>();
        servicios.TryAddScoped<ITransaccionRepositorio, TransaccionRepositorio>();
        servicios.TryAddScoped<Contabilizar>();
        servicios.TryAddScoped<ILimitesNormativosRepositorio, LimitesNormativosRepositorio>();
        servicios.TryAddScoped<VerificarLimites>();
        servicios.TryAddScoped<IControlLavadoRepositorio, ControlLavadoRepositorio>();
        servicios.TryAddScoped<IAlertaLavadoRepositorio, AlertaLavadoRepositorio>();
        servicios.TryAddScoped<IFormularioLicitudRepositorio, FormularioLicitudRepositorio>();
        servicios.TryAddScoped<ServicioControlLavadoEnEfectivo>();
        servicios.AddScoped<IDocumentoCreditoRepositorio, DocumentoCreditoRepositorio>();
        servicios.AddScoped<IExpedienteCreditoRepositorio, ExpedienteCreditoRepositorio>();
        servicios.AddScoped<IAnalisisCreditoRepositorio, AnalisisCreditoRepositorio>();
        servicios.AddScoped<IResolucionComiteRepositorio, ResolucionComiteRepositorio>();
        servicios.AddScoped<ServicioRecibirSolicitudDeCredito>();
        servicios.AddScoped<ServicioCompletarExpedienteDeCredito>();
        servicios.AddScoped<ServicioAnalizarCapacidadDePago>();
        servicios.AddScoped<ServicioResolverSolicitudEnComite>();
        servicios.AddScoped<ServicioConcederCredito>();
        servicios.AddScoped<ServicioDesembolsarCredito>();
    }

    /// <inheritdoc />
    public void MapearEndpoints(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        endpoints.MapGrpcService<CreditoGrpc>()
            .RequireRateLimiting(ServidorGrpc.PoliticaTasaCriticos);
    }
}
