using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Material.Icons;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;

namespace SICAFIN.Escritorio;

/// <summary>Acceso a una sección o a una pantalla autorizada.</summary>
public sealed record AccesoSeccion(string Titulo, IPantalla? Pantalla = null)
{
    /// <summary>Icono institucional compartido por las portadas y los menús.</summary>
    public MaterialIconKind Icono => Titulo == "Créditos atrasados"
        ? MaterialIconKind.Finance
        : Pantalla is { } pantalla ? IconoPantalla(pantalla) : Titulo switch
        {
            "Institución" or "Organización" or "Gobierno" => MaterialIconKind.OfficeBuildingOutline,
            "Caja y ventanilla" => MaterialIconKind.CashRegister,
            "Créditos" => MaterialIconKind.FileDocumentOutline,
            "Contabilidad" or "Registro y cierre" => MaterialIconKind.BookSearchOutline,
            "Tesorería" => MaterialIconKind.BankOutline,
            "Riesgo de cartera" or "Cumplimiento" or "Privacidad y seguridad" => MaterialIconKind.ShieldCheckOutline,
            "Auditoría interna" => MaterialIconKind.ScaleBalance,
            "Reportes" => MaterialIconKind.FileChartOutline,
            "Créditos atrasados" => MaterialIconKind.Finance,
            "Usuarios" or "Socios" => MaterialIconKind.AccountGroupOutline,
            "Productos" or "Ahorros" => MaterialIconKind.PiggyBankOutline,
            _ => MaterialIconKind.CogOutline,
        };

    private static MaterialIconKind IconoPantalla(IPantalla pantalla) => pantalla switch
    {
        PantallaSociosViewModel => MaterialIconKind.AccountMultipleOutline,
        PantallaConsentimientoViewModel => MaterialIconKind.ShieldCheckOutline,
        PantallaAperturaAhorroViewModel => MaterialIconKind.PiggyBankOutline,
        PantallaBloqueosCuentaViewModel => MaterialIconKind.ShieldLockOutline,
        PantallaEmpleadosProveedoresViewModel => MaterialIconKind.BadgeAccountOutline,
        PantallaTurnosCajaViewModel => MaterialIconKind.CashRegister,
        PantallaOperacionesAhorroViewModel => MaterialIconKind.SwapHorizontal,
        PantallaCobrosVentanillaViewModel => MaterialIconKind.CashCheck,
        PantallaMovimientosBovedaViewModel => MaterialIconKind.SafeSquareOutline,
        PantallaSupervisionCajaViewModel => MaterialIconKind.ShieldAccountOutline,
        PantallaSolicitudCreditoViewModel => MaterialIconKind.FileDocumentOutline,
        PantallaComiteYDesembolsoViewModel => MaterialIconKind.CashCheck,
        PantallaGarantiasYGarantesViewModel => MaterialIconKind.ShieldLockOutline,
        PantallaCobranzaYPrecancelacionViewModel => MaterialIconKind.CalendarCheckOutline,
        PantallaRegistroOrganoViewModel => MaterialIconKind.OfficeBuildingOutline,
        PantallaRegistroSesionViewModel => MaterialIconKind.CalendarCheckOutline,
        PantallaAdoptarResolucionViewModel => MaterialIconKind.FileDocumentOutline,
        PantallaContabilidadViewModel => MaterialIconKind.BookSearchOutline,
        PantallaAsientosContablesViewModel => MaterialIconKind.FileDocumentOutline,
        PantallaCuadreAuxiliaresViewModel => MaterialIconKind.ScaleBalance,
        PantallaCierresContablesViewModel => MaterialIconKind.CalendarCheckOutline,
        PantallaNominaViewModel => MaterialIconKind.AccountGroupOutline,
        PantallaPresupuestoViewModel => MaterialIconKind.ChartLine,
        PantallaNotasDebitoCreditoViewModel => MaterialIconKind.SwapHorizontal,
        PantallaEntidadesYCuentasViewModel => MaterialIconKind.BankOutline,
        PantallaConciliacionBancariaViewModel => MaterialIconKind.CashCheck,
        PantallaInversionesViewModel => MaterialIconKind.SafeSquareOutline,
        PantallaOrdenesTesoreriaViewModel => MaterialIconKind.CashRegister,
        PantallaCalificacionYProvisionesViewModel => MaterialIconKind.ShieldCheckOutline,
        PantallaCastigoCreditoViewModel => MaterialIconKind.ShieldLockOutline,
        PantallaReportesContablesViewModel => MaterialIconKind.FileDocumentOutline,
        PantallaEstadosFinancierosViewModel => MaterialIconKind.BookSearchOutline,
        PantallaEstructurasReporteViewModel => MaterialIconKind.UploadOutline,
        PantallaUsuariosViewModel => MaterialIconKind.AccountGroupOutline,
        PantallaCrearRolViewModel => MaterialIconKind.ShieldAccountOutline,
        PantallaSuplenciaViewModel => MaterialIconKind.CalendarCheckOutline,
        PantallaInstitucionViewModel => MaterialIconKind.OfficeBuildingOutline,
        PantallaCajasViewModel => MaterialIconKind.CashRegister,
        PantallaTiposTransaccionViewModel => MaterialIconKind.SwapHorizontal,
        PantallaListasControlViewModel or PantallaFactoresRiesgoViewModel or PantallaSenalesAlertaViewModel
            => MaterialIconKind.ShieldCheckOutline,
        PantallaCatalogosExternosViewModel => MaterialIconKind.CogOutline,
        PantallaCargarCatalogoViewModel => MaterialIconKind.UploadOutline,
        PantallaConsultarTraduccionViewModel => MaterialIconKind.Magnify,
        PantallaNormativaViewModel or PantallaProductosCreditoViewModel => MaterialIconKind.PiggyBankOutline,
        PantallaDignatariosYRequisitosViewModel or PantallaOficialYPlanPrevencionViewModel => MaterialIconKind.BadgeAccountOutline,
        PantallaMultasSociosViewModel or PantallaCanalesPagoViewModel => MaterialIconKind.CashCheck,
        PantallaDebidaDiligenciaYLicitudViewModel or PantallaAlertasLavadoViewModel
            or PantallaPoliticasRiesgoViewModel or PantallaNormasYAlertasViewModel => MaterialIconKind.ShieldCheckOutline,
        PantallaReportesRosViewModel or PantallaReportesResuViewModel
            or PantallaManualCreditoViewModel => MaterialIconKind.FileDocumentOutline,
        PantallaDerechosTitularViewModel or PantallaIncidentesSeguridadViewModel => MaterialIconKind.ShieldLockOutline,
        PantallaAuditoriasYHallazgosViewModel or PantallaPlanesAccionAuditoriaViewModel
            or PantallaIntegridadAuditoriaViewModel or PantallaRevisionCarteraAuditoriaViewModel => MaterialIconKind.ScaleBalance,
        PantallaParametrosYFeriadosViewModel or PantallaDivisionTerritorialViewModel
            or PantallaOperacionTecnicaViewModel => MaterialIconKind.CogOutline,
        _ => MaterialIconKind.FileDocumentOutline,
    };
}

/// <summary>Portada de un nivel de navegación; no posee formularios de captura.</summary>
public sealed record PortadaSeccion(string Titulo, string Ruta, IReadOnlyList<AccesoSeccion> Accesos);

/// <summary>Entrada de navegación o acceso frecuente mostrado en la barra lateral.</summary>
public sealed record ElementoMenuLateral(
    string Clave,
    string Titulo,
    MaterialIconKind Icono,
    string? Seccion = null,
    IPantalla? Pantalla = null,
    bool Seleccionado = false);

public sealed partial class MainWindowViewModel
{
    /// <summary>Portada de navegación abierta en la región de contenido.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarPantallaActiva))]
    [NotifyPropertyChangedFor(nameof(EsModuloInstitucion), nameof(EsModuloContabilidad), nameof(EsModuloReportes), nameof(EsModuloAdministracion))]
    [NotifyPropertyChangedFor(nameof(AccesosRapidosBarraLateral), nameof(ElementosMenuLateral))]
    public partial PortadaSeccion? SeccionAbierta { get; private set; }

    /// <summary>Indica si se muestra la vista funcional en lugar de la portada.</summary>
    public bool MostrarPantallaActiva => SeccionAbierta is null;

    private static readonly Dictionary<string, string> PadresSeccion = new()
    {
        ["Institución"] = "Inicio",
        ["Socios"] = "Institución",
        ["Ahorros"] = "Institución",
        ["Caja y ventanilla"] = "Institución",
        ["Créditos"] = "Institución",
        ["Gobierno"] = "Institución",
        ["Cumplimiento"] = "Institución",
        ["Privacidad y seguridad"] = "Institución",
        ["Auditoría interna"] = "Institución",
        ["Contabilidad"] = "Inicio",
        ["Registro y cierre"] = "Contabilidad",
        ["Tesorería"] = "Contabilidad",
        ["Riesgo de cartera"] = "Contabilidad",
        ["Reportes"] = "Inicio",
        ["Administración"] = "Inicio",
        ["Usuarios"] = "Administración",
        ["Organización"] = "Administración",
        ["Sistema"] = "Administración",
        ["Catálogos"] = "Sistema",
        ["Productos"] = "Administración",
    };

    [RelayCommand]
    private void AbrirSeccion(string? seccion)
    {
        if (!EstaAutenticado || seccion is null || (seccion != "Inicio" && !PadresSeccion.ContainsKey(seccion)))
        {
            return;
        }

        var accesos = ObtenerAccesosSeccion(seccion);
        if (seccion != "Inicio" && accesos.Count == 0)
        {
            return;
        }

        var ruta = seccion;
        for (var nivel = seccion; PadresSeccion.TryGetValue(nivel, out var padre); nivel = padre)
        {
            ruta = $"{padre} › {ruta}";
        }

        SeccionAbierta = new(seccion, ruta, accesos);
    }

    [RelayCommand]
    private void AbrirAccesoSeccion(AccesoSeccion? acceso)
    {
        if (!EstaAutenticado || acceso is null)
        {
            return;
        }

        if (acceso.Pantalla is { } pantalla)
        {
            AbrirPantalla(pantalla);
        }
        else
        {
            AbrirSeccion(acceso.Titulo);
        }
    }

    internal IReadOnlyList<AccesoSeccion> ObtenerAccesosSeccion(string seccion)
    {
        IEnumerable<IPantalla> hojas = seccion switch
        {
            "Socios" => PantallasMenuInstitucion.Where(p => p is PantallaSociosViewModel
                or PantallaConsentimientoViewModel
                or PantallaEmpleadosProveedoresViewModel),
            "Ahorros" => PantallasMenuInstitucion.Where(p => p is PantallaAperturaAhorroViewModel
                or PantallaBloqueosCuentaViewModel or PantallaOperacionesAhorroViewModel),
            "Caja y ventanilla" => PantallasMenuInstitucion.Where(p => p is PantallaTurnosCajaViewModel
                or PantallaCobrosVentanillaViewModel
                or PantallaMovimientosBovedaViewModel
                or PantallaSupervisionCajaViewModel),
            "Créditos" => PantallasMenuInstitucion.Where(p => p is PantallaSolicitudCreditoViewModel
                or PantallaComiteYDesembolsoViewModel
                or PantallaGarantiasYGarantesViewModel
                or PantallaCobranzaYPrecancelacionViewModel),
            "Gobierno" => PantallasMenuInstitucion.Where(p => p is PantallaRegistroOrganoViewModel
                or PantallaRegistroSesionViewModel or PantallaAdoptarResolucionViewModel
                or PantallaDignatariosYRequisitosViewModel or PantallaMultasSociosViewModel),
            "Cumplimiento" => PantallasMenuInstitucion.Where(p => p is PantallaDebidaDiligenciaYLicitudViewModel
                or PantallaAlertasLavadoViewModel or PantallaReportesRosViewModel
                or PantallaReportesResuViewModel or PantallaOficialYPlanPrevencionViewModel),
            "Privacidad y seguridad" => PantallasMenuInstitucion.Where(p => p is PantallaDerechosTitularViewModel
                or PantallaIncidentesSeguridadViewModel),
            "Auditoría interna" => PantallasMenuInstitucion.Where(p => p is PantallaAuditoriasYHallazgosViewModel
                or PantallaPlanesAccionAuditoriaViewModel or PantallaIntegridadAuditoriaViewModel
                or PantallaRevisionCarteraAuditoriaViewModel),
            "Registro y cierre" => PantallasMenuContabilidad.Where(p => p is PantallaContabilidadViewModel
                or PantallaAsientosContablesViewModel or PantallaCuadreAuxiliaresViewModel
                or PantallaCierresContablesViewModel or PantallaNominaViewModel
                or PantallaPresupuestoViewModel or PantallaNotasDebitoCreditoViewModel),
            "Tesorería" => PantallasMenuContabilidad.Where(p => p is PantallaEntidadesYCuentasViewModel
                or PantallaConciliacionBancariaViewModel or PantallaInversionesViewModel
                or PantallaOrdenesTesoreriaViewModel),
            "Riesgo de cartera" => PantallasMenuContabilidad.Where(p => p is PantallaCalificacionYProvisionesViewModel
                or PantallaCastigoCreditoViewModel),
            "Reportes" => PantallasMenuReportes,
            "Usuarios" => PantallasAdminSeguridad,
            "Organización" => PantallasAdminOrganizacion,
            "Sistema" => PantallasAdminSistema.Where(p => p is PantallaTiposTransaccionViewModel
                or PantallaListasControlViewModel or PantallaFactoresRiesgoViewModel or PantallaSenalesAlertaViewModel
                or PantallaParametrosYFeriadosViewModel or PantallaPoliticasRiesgoViewModel or PantallaNormasYAlertasViewModel
                or PantallaOperacionTecnicaViewModel),
            "Catálogos" => PantallasAdminSistema.Where(p => p is PantallaCatalogosExternosViewModel
                or PantallaCargarCatalogoViewModel or PantallaConsultarTraduccionViewModel),
            "Productos" => PantallasAdminProductos,
            _ => [],
        };

        if (string.Equals(seccion, "Reportes", StringComparison.Ordinal))
        {
            var reportes = hojas.Select(p => new AccesoSeccion(p.Titulo, p)).ToList();
            if (AccesoCreditosAtrasadosReportes is { } creditosAtrasados)
            {
                reportes.Add(new AccesoSeccion("Créditos atrasados", creditosAtrasados));
            }

            return reportes;
        }

        return [.. hojas.Select(p => new AccesoSeccion(p.Titulo, p)),
            .. PadresSeccion.Where(par => par.Value == seccion && ObtenerAccesosSeccion(par.Key).Count > 0)
                .Select(par => new AccesoSeccion(par.Key))];
    }
}
