using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D13;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.CajaYTesoreria;
using SICAFIN.Aplicacion.Puertos.PersonasSociosYOrganos;
using SICAFIN.Aplicacion.Puertos.RegulacionYLimites;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Aplicacion.Puertos.TiposCompartidos;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaYTesoreria;
using SICAFIN.Infraestructura.Datos.Repositorios.PersonasSociosYOrganos;
using SICAFIN.Infraestructura.Datos.Repositorios.RegulacionYLimites;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Infraestructura.Datos.Repositorios.TiposCompartidos;
using SICAFIN.Infraestructura.Datos.Seguridad;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Servicio.Modulos.D13;

/// <summary>
/// Registro modular de dependencias y endpoint gRPC para D13 Seguridad y administración
/// (<c>SCRUM-31</c>, <c>SCRUM-32</c>, <c>SCRUM-33</c>, <c>SCRUM-34</c>, <c>SCRUM-35</c>, <c>SCRUM-36</c>;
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
        servicios.AddScoped<ISesionUsuarioRepositorio, SesionUsuarioRepositorio>();
        servicios.AddScoped<IInstitucionRepositorio, InstitucionRepositorio>();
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
            sp.GetRequiredService<IOptions<OpcionesSeguridad>>().Value.MaxIntentosFallidos));
        servicios.AddScoped<ServicioAdministrarUsuariosYRoles>();
        servicios.AddScoped<ServicioDesbloquearODarDeBajaAUnUsuario>();
        servicios.AddScoped<ServicioConfigurarInstitucionYOficinas>();
        servicios.AddScoped<ServicioMantenerCatalogosExternos>();
        servicios.AddScoped<ServicioConfigurarCajasYTiposDeTransaccion>();
        servicios.AddScoped<ServicioMantenerDivisionTerritorialYTiposDeRelacion>();
        servicios.AddScoped<ServicioAtenderDerechosDelTitular>();
        servicios.AddScoped<ServicioGestionarIncidenteDeSeguridad>();
    }

    /// <inheritdoc />
    public void MapearEndpoints(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        // Cada RPC declara su política [EnableRateLimiting] (autenticación vs operaciones críticas).
        endpoints.MapGrpcService<SeguridadYAdministracionGrpc>();
    }
}
