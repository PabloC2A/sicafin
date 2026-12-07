using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Escritorio.Controles.Primitivos;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;

namespace SICAFIN.Escritorio;

public sealed partial class MainWindowViewModel
{
    /// <summary>Pantallas autorizadas visibles para navegación según estado de autenticación y permisos.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarSesionSinModulos))]
    [NotifyPropertyChangedFor(nameof(PantallasBarraLateral), nameof(TienePantallasBarraLateral))]
    [NotifyPropertyChangedFor(nameof(PantallasMenuInstitucion), nameof(TieneMenuInstitucion))]
    [NotifyPropertyChangedFor(nameof(PantallasMenuContabilidad), nameof(TieneMenuContabilidad))]
    [NotifyPropertyChangedFor(nameof(PantallasAdminSeguridad), nameof(PantallasAdminOrganizacion), nameof(PantallasAdminSistema), nameof(PantallasAdminProductos), nameof(TieneMenuAdministracion))]
    public partial IReadOnlyList<IPantalla> Pantallas { get; set; } = [];

    /// <summary>Contador incremental que notifica cambios de menú al actualizar pantallas autorizadas.</summary>
    [ObservableProperty]
    public partial int VersionMenu { get; private set; }

    partial void OnPantallasChanged(IReadOnlyList<IPantalla> value)
    {
        SeccionAbierta = null;
        VersionMenu++;
    }

    /// <summary>Pantallas operativas mostradas en el menú principal de la barra lateral.</summary>
    public IReadOnlyList<IPantalla> PantallasBarraLateral =>
        EstaAutenticado
            ? [.. Pantallas.Where(EsPantallaOperativaLateral)]
            : Pantallas;

    /// <summary>Indica si existen pantallas operativas para mostrar el encabezado del menú lateral.</summary>
    public bool TienePantallasBarraLateral => PantallasBarraLateral.Count > 0;

    /// <summary>Pantallas operativas accesibles bajo el menú desplegable Institución.</summary>
    public IReadOnlyList<IPantalla> PantallasMenuInstitucion =>
        [.. Pantallas.Where(p => p is PantallaSociosViewModel or PantallaConsentimientoViewModel
                or PantallaAperturaAhorroViewModel or PantallaBloqueosCuentaViewModel or PantallaEmpleadosProveedoresViewModel
                or PantallaTurnosCajaViewModel or PantallaOperacionesAhorroViewModel
                or PantallaCobrosVentanillaViewModel or PantallaMovimientosBovedaViewModel or PantallaSupervisionCajaViewModel
                or PantallaSolicitudCreditoViewModel or PantallaComiteYDesembolsoViewModel
                or PantallaGarantiasYGarantesViewModel or PantallaCobranzaYPrecancelacionViewModel
                or PantallaRegistroOrganoViewModel or PantallaRegistroSesionViewModel or PantallaAdoptarResolucionViewModel
                or PantallaDignatariosYRequisitosViewModel or PantallaMultasSociosViewModel
                or PantallaDebidaDiligenciaYLicitudViewModel or PantallaAlertasLavadoViewModel
                or PantallaReportesRosViewModel or PantallaReportesResuViewModel or PantallaOficialYPlanPrevencionViewModel
                or PantallaDerechosTitularViewModel or PantallaIncidentesSeguridadViewModel
                or PantallaAuditoriasYHallazgosViewModel or PantallaPlanesAccionAuditoriaViewModel
                or PantallaIntegridadAuditoriaViewModel or PantallaRevisionCarteraAuditoriaViewModel)
            .OrderBy(p => p switch
            {
                PantallaSociosViewModel => 0,
                PantallaConsentimientoViewModel => 1,
                PantallaAperturaAhorroViewModel => 2,
                PantallaBloqueosCuentaViewModel => 3,
                PantallaEmpleadosProveedoresViewModel => 4,
                PantallaTurnosCajaViewModel => 10,
                PantallaOperacionesAhorroViewModel => 11,
                PantallaCobrosVentanillaViewModel => 12,
                PantallaMovimientosBovedaViewModel => 13,
                PantallaSupervisionCajaViewModel => 14,
                PantallaSolicitudCreditoViewModel => 15,
                PantallaComiteYDesembolsoViewModel => 16,
                PantallaGarantiasYGarantesViewModel => 17,
                PantallaCobranzaYPrecancelacionViewModel => 18,
                PantallaRegistroOrganoViewModel => 20,
                PantallaRegistroSesionViewModel => 21,
                PantallaAdoptarResolucionViewModel => 22,
                PantallaDignatariosYRequisitosViewModel => 23,
                PantallaMultasSociosViewModel => 24,
                PantallaDebidaDiligenciaYLicitudViewModel => 30,
                PantallaAlertasLavadoViewModel => 31,
                PantallaReportesRosViewModel => 32,
                PantallaReportesResuViewModel => 33,
                PantallaOficialYPlanPrevencionViewModel => 34,
                PantallaDerechosTitularViewModel => 40,
                PantallaIncidentesSeguridadViewModel => 41,
                PantallaAuditoriasYHallazgosViewModel => 50,
                PantallaPlanesAccionAuditoriaViewModel => 51,
                PantallaIntegridadAuditoriaViewModel => 52,
                PantallaRevisionCarteraAuditoriaViewModel => 53,
                _ => 99,
            })];

    /// <summary>Indica si el menú Institución de la barra superior tiene accesos autorizados.</summary>
    public bool TieneMenuInstitucion => PantallasMenuInstitucion.Count > 0;

    /// <summary>Indica si la pantalla activa pertenece al módulo Institución.</summary>
    public bool EsModuloInstitucion =>
        PantallaActiva is { } activa && PantallasMenuInstitucion.Contains(activa);

    /// <summary>Pantallas del módulo Contabilidad accesibles desde la barra superior.</summary>
    public IReadOnlyList<IPantalla> PantallasMenuContabilidad =>
        [.. Pantallas.Where(p => p is PantallaContabilidadViewModel
                or PantallaAsientosContablesViewModel or PantallaCuadreAuxiliaresViewModel
                or PantallaCierresContablesViewModel or PantallaNominaViewModel
                or PantallaPresupuestoViewModel or PantallaNotasDebitoCreditoViewModel
                or PantallaEntidadesYCuentasViewModel or PantallaConciliacionBancariaViewModel
                or PantallaInversionesViewModel or PantallaOrdenesTesoreriaViewModel
                or PantallaCalificacionYProvisionesViewModel or PantallaCastigoCreditoViewModel
                or PantallaReportesContablesViewModel or PantallaEstadosFinancierosViewModel
                or PantallaEstructurasReporteViewModel)
            .OrderBy(p => p switch
            {
                PantallaContabilidadViewModel => 0,
                PantallaAsientosContablesViewModel => 1,
                PantallaCuadreAuxiliaresViewModel => 2,
                PantallaCierresContablesViewModel => 3,
                PantallaNominaViewModel => 4,
                PantallaPresupuestoViewModel => 5,
                PantallaNotasDebitoCreditoViewModel => 6,
                PantallaEntidadesYCuentasViewModel => 10,
                PantallaConciliacionBancariaViewModel => 11,
                PantallaInversionesViewModel => 12,
                PantallaOrdenesTesoreriaViewModel => 13,
                PantallaCalificacionYProvisionesViewModel => 20,
                PantallaCastigoCreditoViewModel => 21,
                PantallaReportesContablesViewModel => 30,
                PantallaEstadosFinancierosViewModel => 31,
                PantallaEstructurasReporteViewModel => 32,
                _ => 99,
            })];

    /// <summary>Indica si el menú Contabilidad de la barra superior tiene accesos autorizados.</summary>
    public bool TieneMenuContabilidad => PantallasMenuContabilidad.Count > 0;

    /// <summary>Indica si la pantalla activa pertenece al módulo Contabilidad.</summary>
    public bool EsModuloContabilidad =>
        PantallaActiva is { } activa && PantallasMenuContabilidad.Contains(activa);

    /// <summary>Pantallas de seguridad agrupadas bajo Administración en la barra superior.</summary>
    public IReadOnlyList<IPantalla> PantallasAdminSeguridad =>
        [.. Pantallas.Where(p => p is PantallaUsuariosViewModel or PantallaCrearRolViewModel or PantallaSuplenciaViewModel)
            .OrderBy(p => p is PantallaUsuariosViewModel ? 0 : p is PantallaCrearRolViewModel ? 1 : 2)];

    /// <summary>Pantallas de organización agrupadas bajo Administración en la barra superior.</summary>
    public IReadOnlyList<IPantalla> PantallasAdminOrganizacion =>
        [.. Pantallas.Where(p => p is PantallaInstitucionViewModel or PantallaCajasViewModel or PantallaDivisionTerritorialViewModel)
            .OrderBy(p => p is PantallaInstitucionViewModel ? 0 : p is PantallaCajasViewModel ? 1 : 2)];

    /// <summary>Opciones de Sistema dentro de Administración, en orden de presentación.</summary>
    public IReadOnlyList<IPantalla> PantallasAdminSistema =>
        [.. Pantallas.Where(p => p is PantallaTiposTransaccionViewModel
                or PantallaListasControlViewModel or PantallaFactoresRiesgoViewModel or PantallaSenalesAlertaViewModel
                or PantallaCatalogosExternosViewModel or PantallaCargarCatalogoViewModel or PantallaConsultarTraduccionViewModel
                or PantallaParametrosYFeriadosViewModel or PantallaPoliticasRiesgoViewModel or PantallaNormasYAlertasViewModel
                or PantallaOperacionTecnicaViewModel)
            .OrderBy(p => p switch
            {
                PantallaTiposTransaccionViewModel => 1,
                PantallaCatalogosExternosViewModel => 2,
                PantallaCargarCatalogoViewModel => 3,
                PantallaListasControlViewModel => 5,
                PantallaFactoresRiesgoViewModel => 6,
                PantallaSenalesAlertaViewModel => 7,
                PantallaParametrosYFeriadosViewModel => 8,
                PantallaPoliticasRiesgoViewModel => 9,
                PantallaNormasYAlertasViewModel => 10,
                PantallaOperacionTecnicaViewModel => 11,
                _ => 4,
            })];

    /// <summary>Pantallas de normas y productos agrupadas bajo Administración en la barra superior.</summary>
    public IReadOnlyList<IPantalla> PantallasAdminProductos =>
        [.. Pantallas.Where(p => p is PantallaNormativaViewModel
                or PantallaProductosCreditoViewModel or PantallaCanalesPagoViewModel or PantallaManualCreditoViewModel)
            .OrderBy(p => p switch
            {
                PantallaNormativaViewModel => 0,
                PantallaProductosCreditoViewModel => 1,
                PantallaCanalesPagoViewModel => 2,
                PantallaManualCreditoViewModel => 3,
                _ => 9,
            })];

    /// <summary>Indica si el menú Administración de la barra superior tiene accesos autorizados.</summary>
    public bool TieneMenuAdministracion =>
        PantallasAdminSeguridad.Count > 0
        || PantallasAdminOrganizacion.Count > 0
        || PantallasAdminSistema.Count > 0
        || PantallasAdminProductos.Count > 0;

    /// <summary>Indica si la pantalla activa pertenece al módulo Administración.</summary>
    public bool EsModuloAdministracion => PantallaActiva is { } activa
        && (PantallasAdminSeguridad.Contains(activa) || PantallasAdminOrganizacion.Contains(activa)
            || PantallasAdminSistema.Contains(activa) || PantallasAdminProductos.Contains(activa));

    private static bool EsPantallaOperativaLateral(IPantalla pantalla) =>
        pantalla is not (PantallaAdministracionViewModel or PantallaSociosViewModel
            or PantallaConsentimientoViewModel or PantallaAperturaAhorroViewModel
            or PantallaBloqueosCuentaViewModel or PantallaEmpleadosProveedoresViewModel
            or PantallaTurnosCajaViewModel or PantallaOperacionesAhorroViewModel
            or PantallaCobrosVentanillaViewModel or PantallaMovimientosBovedaViewModel or PantallaSupervisionCajaViewModel
            or PantallaSolicitudCreditoViewModel or PantallaComiteYDesembolsoViewModel
            or PantallaGarantiasYGarantesViewModel or PantallaCobranzaYPrecancelacionViewModel
            or PantallaAdoptarResolucionViewModel or PantallaRegistroOrganoViewModel or PantallaRegistroSesionViewModel
            or PantallaUsuariosViewModel or PantallaCrearRolViewModel or PantallaSuplenciaViewModel
            or PantallaInstitucionViewModel or PantallaCajasViewModel or PantallaTiposTransaccionViewModel
            or PantallaListasControlViewModel or PantallaFactoresRiesgoViewModel or PantallaSenalesAlertaViewModel
            or PantallaCatalogosExternosViewModel or PantallaCargarCatalogoViewModel
            or PantallaConsultarTraduccionViewModel or PantallaContabilidadViewModel
            or PantallaAsientosContablesViewModel or PantallaCuadreAuxiliaresViewModel
            or PantallaCierresContablesViewModel or PantallaNominaViewModel
            or PantallaPresupuestoViewModel or PantallaNotasDebitoCreditoViewModel
            or PantallaEntidadesYCuentasViewModel or PantallaConciliacionBancariaViewModel
            or PantallaInversionesViewModel or PantallaOrdenesTesoreriaViewModel
            or PantallaCalificacionYProvisionesViewModel or PantallaCastigoCreditoViewModel
            or PantallaReportesContablesViewModel or PantallaEstadosFinancierosViewModel
            or PantallaEstructurasReporteViewModel or PantallaNormativaViewModel
            or PantallaDignatariosYRequisitosViewModel or PantallaMultasSociosViewModel
            or PantallaDebidaDiligenciaYLicitudViewModel or PantallaAlertasLavadoViewModel
            or PantallaReportesRosViewModel or PantallaReportesResuViewModel or PantallaOficialYPlanPrevencionViewModel
            or PantallaDerechosTitularViewModel or PantallaIncidentesSeguridadViewModel
            or PantallaAuditoriasYHallazgosViewModel or PantallaPlanesAccionAuditoriaViewModel
            or PantallaIntegridadAuditoriaViewModel or PantallaRevisionCarteraAuditoriaViewModel
            or PantallaProductosCreditoViewModel or PantallaCanalesPagoViewModel or PantallaManualCreditoViewModel
            or PantallaParametrosYFeriadosViewModel or PantallaPoliticasRiesgoViewModel or PantallaNormasYAlertasViewModel
            or PantallaDivisionTerritorialViewModel or PantallaOperacionTecnicaViewModel);

    /// <summary>Indica si la barra lateral está contraída a modo compacto.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BarraLateralExpandida), nameof(AnchoBarraLateral), nameof(TextoAlternarBarraLateral), nameof(IconoAlternarBarraLateral))]
    public partial bool BarraLateralColapsada { get; set; }

    /// <summary>Indica si la barra lateral muestra los rótulos completos.</summary>
    public bool BarraLateralExpandida => !BarraLateralColapsada;

    /// <summary>Ancho visual actual de la barra lateral según su estado.</summary>
    public double AnchoBarraLateral => BarraLateralColapsada ? 64 : 240;

    /// <summary>Etiqueta accesible del botón para alternar el panel lateral.</summary>
    public string TextoAlternarBarraLateral => BarraLateralColapsada ? "Expandir menú lateral" : "Contraer menú lateral";

    /// <summary>Icono contextual para alternar la barra lateral.</summary>
    public IconoSicafin IconoAlternarBarraLateral => BarraLateralColapsada ? IconoSicafin.PanelExpandir : IconoSicafin.Menu;

    /// <summary>Título visible de la pantalla activa en la barra superior.</summary>
    public string TituloPantallaActiva => PantallaActiva?.Titulo ?? "SICAFIN";

    /// <summary>Nombre del módulo al que pertenece la pantalla activa.</summary>
    public string ModuloPantallaActiva => PantallaActiva?.Modulo ?? "Sistema financiero";

    /// <summary>Alterna entre barra lateral expandida y compacta.</summary>
    [RelayCommand]
    private void AlternarBarraLateral() => BarraLateralColapsada = !BarraLateralColapsada;

    /// <summary>Activa la pantalla seleccionada en la región de contenido.</summary>
    [RelayCommand]
    private void AbrirPantalla(IPantalla? pantalla)
    {
        if (pantalla is not null && (Pantallas.Contains(pantalla) || (!EstaAutenticado && _todasLasPantallas.Contains(pantalla))))
        {
            SeccionAbierta = null;
            PantallaActiva = pantalla;
        }
    }

}
