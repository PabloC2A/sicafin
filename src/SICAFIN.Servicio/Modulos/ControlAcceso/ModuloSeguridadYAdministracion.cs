using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.GestionDocumental;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.CajaOperativa;
using SICAFIN.Aplicacion.Puertos.Catalogos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.GestionDocumental;
using SICAFIN.Aplicacion.Puertos.Regulacion;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaOperativa;
using SICAFIN.Infraestructura.Datos.Repositorios.Catalogos;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.GestionDocumental;
using SICAFIN.Infraestructura.Datos.Repositorios.Regulacion;
using SICAFIN.Infraestructura.Datos.Repositorios.Socios;
using SICAFIN.Infraestructura.Datos.Seguridad;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Servicio.Modulos.ControlAcceso;

/// <summary>
/// Registro modular de dependencias y endpoint gRPC para seguridad y administración
///
/// descubierto automáticamente por <see cref="RegistroServicios"/>).
/// </summary>
public sealed class ModuloSeguridadYAdministracion : IModuloServicio
{
    /// <inheritdoc />
    public void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        ArgumentNullException.ThrowIfNull(configuracion);

        servicios.AddSingleton<IDerivadorClaves, DerivadorClaves>();
        servicios.AddScoped<UsuarioRepositorio>();
        servicios.AddScoped<IUsuarioRepositorio>(sp => sp.GetRequiredService<UsuarioRepositorio>());
        servicios.AddScoped<IUsuarioAdministracionRepositorio>(sp => sp.GetRequiredService<UsuarioRepositorio>());
        servicios.AddScoped<IUsuarioAccesoRepositorio>(sp => sp.GetRequiredService<UsuarioRepositorio>());
        servicios.AddScoped<IRolRepositorio, RolRepositorio>();
        servicios.AddScoped<ISuplenciaRolRepositorio, SuplenciaRolRepositorio>();
        servicios.AddScoped<SesionUsuarioRepositorio>();
        servicios.AddScoped<ISesionUsuarioRepositorio>(sp => sp.GetRequiredService<SesionUsuarioRepositorio>());
        servicios.AddScoped<IRepositorioDesbloqueoSesion>(sp => sp.GetRequiredService<SesionUsuarioRepositorio>());
        servicios.AddSingleton<IActividadDesbloqueoSesion>(sp => sp.GetRequiredService<ValidadorSesion>());
        servicios.AddScoped(sp => new ServicioDesbloquearSesion(
            sp.GetRequiredService<IUnidadDeTrabajo>(),
            sp.GetRequiredService<IUsuarioRepositorio>(),
            sp.GetRequiredService<ISesionUsuarioRepositorio>(),
            sp.GetRequiredService<IRepositorioDesbloqueoSesion>(),
            sp.GetRequiredService<IActividadDesbloqueoSesion>(),
            sp.GetRequiredService<IDerivadorClaves>(),
            sp.GetRequiredService<ISesion>(),
            sp.GetRequiredService<TimeProvider>(),
            sp.GetRequiredService<IOptions<OpcionesSeguridad>>().Value.MaxIntentosFallidos,
            sp.GetRequiredService<IOptions<OpcionesSeguridad>>().Value.MinutosExpiracionAbsoluta));
        servicios.AddScoped<IInstitucionRepositorio, InstitucionRepositorio>();
        servicios.AddScoped<ICapacidadInstitucionalRepositorio, CapacidadInstitucionalRepositorio>();
        servicios.AddScoped<EvaluadorCapacidadInstitucional>();
        servicios.AddScoped<ServicioConfigurarCapacidadesInstitucionales>();
        servicios.AddScoped<IReferenciaAutorizacionRepositorio, ReferenciaAutorizacionRepositorio>();
        servicios.AddScoped<IEventoOperacionRepositorio, EventoOperacionRepositorio>();
        servicios.AddScoped<ServicioAutorizacionesExternas>();
        servicios.AddScoped<ServicioHistorialAuditoria>();
        servicios.AddScoped<IParametroInstitucionalRepositorio, ParametroInstitucionalRepositorio>();
        servicios.AddScoped<IPoliticaInstitucionalRepositorio, PoliticaInstitucionalRepositorio>();
        servicios.AddScoped<IDocumentoFinancieroRepositorio, DocumentoFinancieroRepositorio>();
        servicios.AddScoped<ServicioParametrosInstitucionales>();
        servicios.AddScoped<ServicioPoliticasYDocumentosFinancieros>();
        servicios.AddScoped<IOficinaRepositorio, OficinaRepositorio>();
        servicios.AddScoped<IVinculoComunRepositorio, VinculoComunRepositorio>();
        servicios.AddScoped<IEnteReguladorRepositorio, EnteReguladorRepositorio>();
        servicios.AddScoped<ICatalogoExternoRepositorio, CatalogoExternoRepositorio>();
        servicios.AddScoped<IJerarquiaNormativaRepositorio, JerarquiaNormativaRepositorio>();
        servicios.AddScoped<IPoliticaRetencionRepositorio, PoliticaRetencionRepositorio>();
        servicios.TryAddScoped<EjecutorComandoIdempotente>();
        servicios.AddScoped<ICajaRepositorio, CajaRepositorio>();
        servicios.AddScoped<ITipoTransaccionRepositorio, TipoTransaccionRepositorio>();
        servicios.AddScoped<IProvinciaRepositorio, ProvinciaRepositorio>();
        servicios.AddScoped<ICantonRepositorio, CantonRepositorio>();
        servicios.AddScoped<IParroquiaRepositorio, ParroquiaRepositorio>();
        servicios.AddScoped<ITipoRelacionRepositorio, TipoRelacionRepositorio>();
        servicios.AddScoped<IAccesoDatoPersonalRepositorio, AccesoDatoPersonalRepositorio>();
        servicios.AddScoped<ISolicitudDerechoDatosRepositorio, SolicitudDerechoDatosRepositorio>();
        servicios.AddScoped<IIncidenteSeguridadRepositorio, IncidenteSeguridadRepositorio>();
        servicios.TryAddScoped<IEventoBitacoraRepositorio, EventoBitacoraRepositorio>();
        servicios.TryAddScoped<ISelloBitacoraRepositorio, SelloBitacoraRepositorio>();
        servicios.TryAddScoped<IBitacora, Bitacora>();
        servicios.AddScoped(sp => new ServicioIniciarSesion(
            sp.GetRequiredService<IUnidadDeTrabajo>(),
            sp.GetRequiredService<IUsuarioRepositorio>(),
            sp.GetRequiredService<ISesionUsuarioRepositorio>(),
            sp.GetRequiredService<IDerivadorClaves>(),
            sp.GetRequiredService<ISesion>(),
            sp.GetRequiredService<TimeProvider>(),
            sp.GetRequiredService<IOptions<OpcionesSeguridad>>().Value.MaxIntentosFallidos,
            sp.GetRequiredService<ICapacidadInstitucionalRepositorio>(),
            sp.GetRequiredService<IRepositorioDesbloqueoSesion>(),
            sp.GetRequiredService<IActividadDesbloqueoSesion>()));
        servicios.AddScoped<ServicioAdministrarUsuariosYRoles>();
        servicios.AddScoped<ServicioAprovisionarAdministradorInicial>();
        servicios.AddScoped<ServicioDesbloquearODarDeBajaAUnUsuario>();
        servicios.AddScoped<ServicioConfigurarInstitucionYOficinas>();
        servicios.AddScoped<ServicioMantenerCatalogosExternos>();
        servicios.AddScoped<ServicioConfigurarCajasYTiposDeTransaccion>();
        servicios.AddScoped<ServicioMantenerDivisionTerritorialYTiposDeRelacion>();
        servicios.AddScoped<ServicioAtenderDerechosDelTitular>();
        servicios.AddScoped<ServicioGestionarIncidenteDeSeguridad>();
        servicios.TryAddScoped<EjecutorConsultaAutorizada>();
        servicios.AddScoped<ServicioListarEvidenciasIncidente>();
        servicios.AddScoped<IListarEvidenciasIncidenteRepositorio, ListadoEvidenciasIncidenteRepositorio>();
    }

    /// <inheritdoc />
    public void MapearEndpoints(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        // Cada RPC declara su política [EnableRateLimiting] (autenticación vs operaciones críticas).
        endpoints.MapGrpcService<SeguridadYAdministracionGrpc>();
    }
}
