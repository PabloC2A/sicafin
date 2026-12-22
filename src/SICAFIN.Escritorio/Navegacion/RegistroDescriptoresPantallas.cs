using System.Collections.Frozen;
using Material.Icons;
using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio.Pantallas;

namespace SICAFIN.Escritorio.Navegacion;

/// <summary>
/// Fuente única de verdad (SSOT) de la arquitectura de navegación y acceso de las pantallas del escritorio:
/// ubicación en barra superior, subgrupo administrativo, sección de portada, orden, icono, accesos rápidos
/// y regla de autorización por sesión.
///</summary>
public static class RegistroDescriptoresPantallas
{
    private static readonly DescriptorPantalla[] Lista =
    [
        // Acceso (no aparece en menús de sesión iniciada ni en accesos laterales operativos)
        new(typeof(PantallaAdministracionViewModel), ModuloMenuSuperior.Ninguno, GrupoAdministracion.Ninguno, string.Empty, 0, MaterialIconKind.Login, (_, _) => false),

        // ---------- Institución · Socios ----------
        new(typeof(PantallaSociosViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Socios", 0, MaterialIconKind.AccountMultipleOutline,
            (s, p) => s.TieneAlgunaCapacidad(p.Permisos)
                || s.TieneAlgunaCapacidad([CatalogoPermisos.LiquidarHaberesCalcular, CatalogoPermisos.LiquidarHaberesPagar]),
            OrdenAccesoRapido: 5, TituloAccesoRapido: "Personas y socios"),
        new(typeof(PantallaFichaSocioViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Socios", 1, MaterialIconKind.CardAccountDetailsOutline, EvaluarDefecto),
        new(typeof(PantallaAdmisionSocioViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Socios", 2, MaterialIconKind.AccountCheckOutline, EvaluarDefecto),
        new(typeof(PantallaBajaSocioViewModel), ModuloMenuSuperior.Ninguno, GrupoAdministracion.Ninguno, string.Empty, 0, MaterialIconKind.AccountRemoveOutline, EvaluarDefecto),
        new(typeof(PantallaLiquidacionHaberesViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Socios", 4, MaterialIconKind.CashMultiple, EvaluarDefecto),
        new(typeof(PantallaConsentimientoViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Socios", 5, MaterialIconKind.ShieldCheckOutline,
            EvaluarDefecto),
        new(typeof(PantallaEmpleadosProveedoresViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Socios", 6, MaterialIconKind.BadgeAccountOutline,
            EvaluarDefecto),

        // ---------- Institución · Ahorros ----------
        new(typeof(PantallaAperturaAhorroViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Ahorros", 2, MaterialIconKind.PiggyBankOutline,
            (sesion, pantalla) => EvaluarDefecto(sesion, pantalla) || sesion.TieneAlgunaCapacidad(
                [CatalogoPermisos.DepositarAhorro, CatalogoPermisos.RetirarAhorro, CatalogoPermisos.TransferirEntreCuentas,
                 CatalogoPermisos.AplicarOrdenJudicialAUnaCuenta])),
        new(typeof(PantallaBloqueosCuentaViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Ahorros", 3, MaterialIconKind.ShieldLockOutline,
            EvaluarDefecto),
        new(typeof(PantallaOperacionesAhorroViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Ahorros", 11, MaterialIconKind.SwapHorizontal,
            EvaluarDefecto,
            OrdenAccesoRapido: 4, TituloAccesoRapido: "Depósitos y retiros"),

        // ---------- Institución · Caja y ventanilla ----------
        new(typeof(PantallaTurnosCajaViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Caja y ventanilla", 10, MaterialIconKind.CashRegister,
            EvaluarDefecto,
            OrdenAccesoRapido: 0, TituloAccesoRapido: "Turnos de caja"),
        new(typeof(PantallaCobrosVentanillaViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Caja y ventanilla", 12, MaterialIconKind.CashCheck,
            EvaluarDefecto,
            OrdenAccesoRapido: 1, TituloAccesoRapido: "Cobros de ventanilla"),
        new(typeof(PantallaMovimientosBovedaViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Caja y ventanilla", 13, MaterialIconKind.SafeSquareOutline,
            EvaluarDefecto),
        new(typeof(PantallaSupervisionCajaViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Caja y ventanilla", 14, MaterialIconKind.ShieldAccountOutline,
            EvaluarDefecto),
        new(typeof(PantallaRecaudacionCompuestaViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Caja y ventanilla", 15, MaterialIconKind.CashMultiple,
            EvaluarDefecto),

        // ---------- Institución · Créditos ----------
        new(typeof(PantallaListadoCreditoViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Créditos", 14, MaterialIconKind.FormatListBulleted, EvaluarDefecto),
        new(typeof(PantallaSolicitudCreditoViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Créditos", 15, MaterialIconKind.FileDocumentOutline,
            EvaluarDefecto,
            OrdenAccesoRapido: 2, TituloAccesoRapido: "Solicitud de crédito"),
        new(typeof(PantallaComiteYDesembolsoViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Créditos", 16, MaterialIconKind.CashCheck,
            EvaluarDefecto),
        new(typeof(PantallaGarantiasYGarantesViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Créditos", 17, MaterialIconKind.ShieldLockOutline,
            EvaluarDefecto),
        new(typeof(PantallaCobranzaYPrecancelacionViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Créditos", 18, MaterialIconKind.CalendarCheckOutline,
            (s, p) => s.TieneAccesoOperativoOLectura(p.Permisos) || s.TieneCapacidad(CatalogoPermisos.CobranzaLectura),
            OrdenAccesoRapido: 3, TituloAccesoRapido: "Cobranza y mora"),

        // ---------- Institución · Gobierno ----------
        new(typeof(PantallaRegistroOrganoViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Gobierno", 20, MaterialIconKind.OfficeBuildingOutline,
            EvaluarDefecto),
        new(typeof(PantallaRegistroSesionViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Gobierno", 21, MaterialIconKind.CalendarCheckOutline,
            EvaluarDefecto),
        new(typeof(PantallaAdoptarResolucionViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Gobierno", 22, MaterialIconKind.FileDocumentOutline,
            EvaluarDefecto),
        new(typeof(PantallaDignatariosYRequisitosViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Gobierno", 23, MaterialIconKind.BadgeAccountOutline,
            EvaluarDefecto),
        new(typeof(PantallaMultasSociosViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Gobierno", 24, MaterialIconKind.CashCheck,
            EvaluarDefecto),

        // ---------- Institución · Cumplimiento ----------
        new(typeof(PantallaDebidaDiligenciaYLicitudViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Cumplimiento", 30, MaterialIconKind.ShieldCheckOutline,
            EvaluarDefecto),
        new(typeof(PantallaAlertasLavadoViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Cumplimiento", 31, MaterialIconKind.ShieldCheckOutline,
            EvaluarDefecto,
            OrdenAccesoRapido: 8, TituloAccesoRapido: "Alertas de lavado"),
        new(typeof(PantallaReportesRosViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Cumplimiento", 32, MaterialIconKind.FileDocumentOutline,
            EvaluarDefecto),
        new(typeof(PantallaReportesResuViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Cumplimiento", 33, MaterialIconKind.FileDocumentOutline,
            EvaluarDefecto),
        new(typeof(PantallaOficialYPlanPrevencionViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Cumplimiento", 34, MaterialIconKind.BadgeAccountOutline,
            EvaluarDefecto),

        // ---------- Institución · Privacidad y seguridad ----------
        new(typeof(PantallaDerechosTitularViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Privacidad y seguridad", 40, MaterialIconKind.ShieldLockOutline,
            EvaluarDefecto),
        new(typeof(PantallaIncidentesSeguridadViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Privacidad y seguridad", 41, MaterialIconKind.ShieldLockOutline,
            EvaluarDefecto),

        // ---------- Institución · Historial de auditoría y verificación ----------
        new(typeof(PantallaHistorialAuditoriaViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Historial de auditoría", 47, MaterialIconKind.History,
            (s, _) => s.TieneAlgunaCapacidad([
                CatalogoPermisos.AuditoriaConsultar,
                CatalogoPermisos.AuditoriaVerificarIntegridad,
            ])),
        new(typeof(PantallaIntegridadAuditoriaViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Historial de auditoría", 48, MaterialIconKind.ShieldCheckOutline,
            (s, p) => s.TieneAlgunaCapacidad([
                CatalogoPermisos.AuditoriaConsultar,
                CatalogoPermisos.AuditoriaVerificarIntegridad,
            ]) || s.TieneAccesoOperativoOLectura(p.Permisos)),

        // ---------- Institución · Auditoría interna (deshabilitada por defecto si capacidad es externa) ----------
        new(typeof(PantallaAuditoriasYHallazgosViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Auditoría interna", 50, MaterialIconKind.ScaleBalance,
            (s, _) => s.TieneCapacidad(CatalogoPermisos.AuditoriaInterna),
            OrdenAccesoRapido: 9, TituloAccesoRapido: "Auditorías y hallazgos"),
        new(typeof(PantallaPlanesAccionAuditoriaViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Auditoría interna", 51, MaterialIconKind.ScaleBalance,
            EvaluarDefecto),
        new(typeof(PantallaRevisionCarteraAuditoriaViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Auditoría interna", 53, MaterialIconKind.ScaleBalance,
            EvaluarDefecto),

        // ---------- Contabilidad · Registro y cierre ----------
        new(typeof(PantallaContabilidadViewModel), ModuloMenuSuperior.Contabilidad, GrupoAdministracion.Ninguno, "Registro y cierre", 0, MaterialIconKind.BookSearchOutline,
            EvaluarDefecto),
        new(typeof(PantallaAsientosContablesViewModel), ModuloMenuSuperior.Contabilidad, GrupoAdministracion.Ninguno, "Registro y cierre", 1, MaterialIconKind.FileDocumentOutline,
            EvaluarDefecto,
            OrdenAccesoRapido: 6, TituloAccesoRapido: "Asientos contables"),
        new(typeof(PantallaCuadreAuxiliaresViewModel), ModuloMenuSuperior.Contabilidad, GrupoAdministracion.Ninguno, "Registro y cierre", 2, MaterialIconKind.ScaleBalance,
            EvaluarDefecto),
        new(typeof(PantallaCierresContablesViewModel), ModuloMenuSuperior.Contabilidad, GrupoAdministracion.Ninguno, "Registro y cierre", 3, MaterialIconKind.CalendarCheckOutline,
            EvaluarDefecto),
        new(typeof(PantallaNominaViewModel), ModuloMenuSuperior.Contabilidad, GrupoAdministracion.Ninguno, "Registro y cierre", 4, MaterialIconKind.AccountGroupOutline,
            EvaluarDefecto),
        new(typeof(PantallaPresupuestoViewModel), ModuloMenuSuperior.Contabilidad, GrupoAdministracion.Ninguno, "Registro y cierre", 5, MaterialIconKind.ChartLine,
            EvaluarDefecto),
        new(typeof(PantallaNotasDebitoCreditoViewModel), ModuloMenuSuperior.Contabilidad, GrupoAdministracion.Ninguno, "Registro y cierre", 6, MaterialIconKind.SwapHorizontal,
            EvaluarDefecto),

        // ---------- Contabilidad · Tesorería ----------
        new(typeof(PantallaEntidadesYCuentasViewModel), ModuloMenuSuperior.Contabilidad, GrupoAdministracion.Ninguno, "Tesorería", 10, MaterialIconKind.BankOutline,
            EvaluarDefecto),
        new(typeof(PantallaConciliacionBancariaViewModel), ModuloMenuSuperior.Contabilidad, GrupoAdministracion.Ninguno, "Tesorería", 11, MaterialIconKind.CashCheck,
            EvaluarDefecto),
        new(typeof(PantallaInversionesViewModel), ModuloMenuSuperior.Contabilidad, GrupoAdministracion.Ninguno, "Tesorería", 12, MaterialIconKind.SafeSquareOutline,
            EvaluarDefecto),
        new(typeof(PantallaOrdenesTesoreriaViewModel), ModuloMenuSuperior.Contabilidad, GrupoAdministracion.Ninguno, "Tesorería", 13, MaterialIconKind.CashRegister,
            EvaluarDefecto),

        // ---------- Contabilidad · Riesgo de cartera ----------
        new(typeof(PantallaCalificacionYProvisionesViewModel), ModuloMenuSuperior.Contabilidad, GrupoAdministracion.Ninguno, "Riesgo de cartera", 20, MaterialIconKind.ShieldCheckOutline,
            EvaluarDefecto),
        new(typeof(PantallaCastigoCreditoViewModel), ModuloMenuSuperior.Contabilidad, GrupoAdministracion.Ninguno, "Riesgo de cartera", 21, MaterialIconKind.ShieldLockOutline,
            EvaluarDefecto),

        // ---------- Reportes ----------
        new(typeof(PantallaReportesContablesViewModel), ModuloMenuSuperior.Reportes, GrupoAdministracion.Ninguno, "Reportes", 0, MaterialIconKind.FileDocumentOutline,
            (s, _) => s.TieneAlgunaCapacidad([
                CatalogoPermisos.ConsultarReportesContablesBasicos,
                CatalogoPermisos.ConsultarOtrosReportesContables,
                CatalogoPermisos.EmitirEstadosFinancieros,
                CatalogoPermisos.MantenerPlanDeCuentasYMatrizContable,
            ]),
            OrdenAccesoRapido: 7, TituloAccesoRapido: "Reportes contables"),
        new(typeof(PantallaEstadosFinancierosViewModel), ModuloMenuSuperior.Reportes, GrupoAdministracion.Ninguno, "Reportes", 1, MaterialIconKind.BookSearchOutline,
            (s, _) => s.TieneCapacidad(CatalogoPermisos.EmitirEstadosFinancieros)),
        new(typeof(PantallaEstructurasReporteViewModel), ModuloMenuSuperior.Reportes, GrupoAdministracion.Ninguno, "Reportes", 2, MaterialIconKind.UploadOutline,
            (s, p) => s.TieneAccesoOperativoOLectura(p.Permisos) || s.TieneCapacidad(CatalogoPermisos.EstructurasReporteLectura)),

        // ---------- Administración · Seguridad ----------
        new(typeof(PantallaUsuariosViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Seguridad, "Usuarios", 0, MaterialIconKind.AccountGroupOutline,
            (s, p) => s.TieneCapacidad(CatalogoPermisos.UsuariosVer) || s.TieneAlgunaCapacidad(p.Permisos)),
        new(typeof(PantallaCrearRolViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Seguridad, "Usuarios", 1, MaterialIconKind.ShieldAccountOutline,
            (s, p) => s.TieneCapacidad(CatalogoPermisos.RolesVer) || s.TieneAlgunaCapacidad(p.Permisos)),
        new(typeof(PantallaSuplenciaViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Seguridad, "Usuarios", 2, MaterialIconKind.CalendarCheckOutline,
            (s, _) => s.TieneCapacidad(CatalogoPermisos.SuplenciaRegistrar) || s.TieneCapacidad(CatalogoPermisos.SuplenciaCerrar)),

        // ---------- Administración · Organización ----------
        new(typeof(PantallaInstitucionViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Organizacion, "Organización", 0, MaterialIconKind.OfficeBuildingOutline,
            (s, _) => s.TieneCapacidad(CatalogoPermisos.InstitucionVer)),
        new(typeof(PantallaCajasViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Organizacion, "Organización", 1, MaterialIconKind.CashRegister,
            EvaluarDefecto),
        new(typeof(PantallaDivisionTerritorialViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Organizacion, "Organización", 2, MaterialIconKind.CogOutline,
            EvaluarDefecto),
        new(typeof(PantallaCapacidadesInstitucionalesViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Organizacion, "Organización", 3, MaterialIconKind.ToggleSwitchOutline,
            (s, _) => s.TieneCapacidad(CatalogoPermisos.ConfigurarCapacidadesInstitucionales)),
        new(typeof(PantallaAutorizacionesExternasViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Organizacion, "Organización", 4, MaterialIconKind.FileSign,
            (s, _) => s.TieneAlgunaCapacidad([
                CatalogoPermisos.InstitucionVer,
                CatalogoPermisos.ConfigurarCapacidadesInstitucionales,
                CatalogoPermisos.AdmitirSocio,
                CatalogoPermisos.RecibirSolicitudDeCredito,
            ])),
        new(typeof(PantallaGestionDocumentalViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Organizacion, "Organización", 5, MaterialIconKind.FolderFileOutline,
            (s, _) => s.TieneAlgunaCapacidad([
                CatalogoPermisos.DocumentosConsultar,
                CatalogoPermisos.DocumentosAdjuntar,
                CatalogoPermisos.InstitucionVer,
                CatalogoPermisos.ConfigurarCapacidadesInstitucionales,
            ])),

        // ---------- Administración · Sistema y Catálogos ----------
        new(typeof(PantallaTiposTransaccionViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Sistema, "Sistema", 1, MaterialIconKind.SwapHorizontal,
            EvaluarDefecto),
        new(typeof(PantallaCatalogosExternosViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Sistema, "Catálogos", 2, MaterialIconKind.CogOutline,
            EvaluarDefecto),
        new(typeof(PantallaCargarCatalogoViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Sistema, "Catálogos", 3, MaterialIconKind.UploadOutline,
            EvaluarDefecto),
        new(typeof(PantallaConsultarTraduccionViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Sistema, "Catálogos", 4, MaterialIconKind.Magnify,
            EvaluarDefecto),
        new(typeof(PantallaListasControlViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Sistema, "Sistema", 5, MaterialIconKind.ShieldCheckOutline,
            EvaluarDefecto),
        new(typeof(PantallaFactoresRiesgoViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Sistema, "Sistema", 6, MaterialIconKind.ShieldCheckOutline,
            EvaluarDefecto),
        new(typeof(PantallaSenalesAlertaViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Sistema, "Sistema", 7, MaterialIconKind.ShieldCheckOutline,
            EvaluarDefecto),
        new(typeof(PantallaParametrosInstitucionalesViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Sistema, "Parámetros y feriados", 8, MaterialIconKind.CogOutline,
            (s, p) => s.TieneAlgunaCapacidad([
                CatalogoPermisos.VersionarParametroNormativo,
                CatalogoPermisos.InstitucionVer,
                CatalogoPermisos.ConfigurarCapacidadesInstitucionales,
            ]) || EvaluarDefecto(s, p)),
        new(typeof(PantallaParametrosNormativosViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Sistema, "Parámetros y feriados", 9, MaterialIconKind.CogOutline,
            (s, p) => s.TieneAlgunaCapacidad([
                CatalogoPermisos.VersionarParametroNormativo,
                CatalogoPermisos.InstitucionVer,
                CatalogoPermisos.ConfigurarCapacidadesInstitucionales,
            ]) || EvaluarDefecto(s, p)),
        new(typeof(PantallaTasasAlivioRequisitosViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Sistema, "Parámetros y feriados", 10, MaterialIconKind.CogOutline,
            (s, p) => s.TieneAlgunaCapacidad([
                CatalogoPermisos.VersionarParametroNormativo,
                CatalogoPermisos.InstitucionVer,
                CatalogoPermisos.ConfigurarCapacidadesInstitucionales,
            ]) || EvaluarDefecto(s, p)),
        new(typeof(PantallaCalendarioFeriadosViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Sistema, "Parámetros y feriados", 11, MaterialIconKind.CalendarOutline,
            (s, p) => s.TieneAlgunaCapacidad([
                CatalogoPermisos.VersionarParametroNormativo,
                CatalogoPermisos.InstitucionVer,
                CatalogoPermisos.ConfigurarCapacidadesInstitucionales,
            ]) || EvaluarDefecto(s, p)),
        new(typeof(PantallaPoliticasRiesgoViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Sistema, "Sistema", 12, MaterialIconKind.ShieldCheckOutline,
            EvaluarDefecto),
        new(typeof(PantallaNormasYAlertasViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Sistema, "Sistema", 13, MaterialIconKind.ShieldCheckOutline,
            EvaluarDefecto),
        new(typeof(PantallaSelladoYMigracionBaseViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Sistema, "Operación técnica", 14, MaterialIconKind.ShieldCheckOutline,
            EvaluarDefecto),
        new(typeof(PantallaProcesosFinancierosViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Sistema, "Operación técnica", 15, MaterialIconKind.Finance,
            EvaluarDefecto),
        new(typeof(PantallaCuentasGrupoYCumplimientoViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Sistema, "Operación técnica", 16, MaterialIconKind.CogOutline,
            EvaluarDefecto),

        // ---------- Administración · Productos ----------
        new(typeof(PantallaNormativaViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Productos, "Productos", 0, MaterialIconKind.PiggyBankOutline,
            EvaluarDefecto),
        new(typeof(PantallaProductosCreditoViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Productos, "Productos", 1, MaterialIconKind.PiggyBankOutline,
            EvaluarDefecto),
        new(typeof(PantallaCanalesPagoViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Productos, "Productos", 2, MaterialIconKind.CashCheck,
            EvaluarDefecto),
        new(typeof(PantallaManualCreditoViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Productos, "Productos", 3, MaterialIconKind.FileDocumentOutline,
            EvaluarDefecto),
    ];

    private static readonly FrozenDictionary<Type, DescriptorPantalla> PorTipo =
        Lista.ToFrozenDictionary(d => d.TipoPantalla);

    private static readonly DescriptorPantalla[] AccesosRapidosOrdenados =
        [.. Lista.Where(d => d.OrdenAccesoRapido.HasValue).OrderBy(d => d.OrdenAccesoRapido!.Value)];

    /// <summary>Descriptores ordenados elegibles para los accesos frecuentes de la barra lateral.</summary>
    public static IReadOnlyList<DescriptorPantalla> AccesosRapidos => AccesosRapidosOrdenados;

    internal static IEnumerable<Type> TiposRegistrados => PorTipo.Keys;

    /// <summary>Indica si el tipo de pantalla está catalogado en la navegación institucional.</summary>
    public static bool EstaRegistrada(Type tipoPantalla) => PorTipo.ContainsKey(tipoPantalla);

    /// <summary>Obtiene el descriptor registrado para una pantalla o <c>null</c> si es una pantalla personalizada.</summary>
    public static DescriptorPantalla? Obtener(Type tipoPantalla) =>
        PorTipo.TryGetValue(tipoPantalla, out var descriptor) ? descriptor : null;

    /// <summary>Obtiene el icono institucional de una pantalla.</summary>
    public static MaterialIconKind ObtenerIcono(Type tipoPantalla) =>
        PorTipo.TryGetValue(tipoPantalla, out var descriptor)
            ? descriptor.Icono
            : MaterialIconKind.FileDocumentOutline;

    /// <summary>Evalúa si la sesión autenticada está autorizada a visualizar la pantalla indicada.</summary>
    public static bool PuedeAcceder(IPantalla pantalla, ContextoSesionCliente sesion) =>
        PorTipo.TryGetValue(pantalla.GetType(), out var descriptor)
            ? descriptor.PuedeAcceder(sesion, pantalla)
            : EvaluarDefecto(sesion, pantalla);

    /// <summary>Filtra y ordena pantallas autorizadas que pertenecen a un menú superior.</summary>
    public static IReadOnlyList<IPantalla> FiltrarPorModulo(
        IEnumerable<IPantalla> pantallas,
        ModuloMenuSuperior modulo) =>
        [.. pantallas
            .Select(p => (Pantalla: p, Descriptor: Obtener(p.GetType())))
            .Where(x => x.Descriptor is { } d && d.ModuloMenu == modulo)
            .OrderBy(x => x.Descriptor!.OrdenMenu)
            .Select(x => x.Pantalla)];

    /// <summary>Filtra y ordena pantallas autorizadas de un subgrupo administrativo.</summary>
    public static IReadOnlyList<IPantalla> FiltrarPorGrupoAdmin(
        IEnumerable<IPantalla> pantallas,
        GrupoAdministracion grupo) =>
        [.. pantallas
            .Select(p => (Pantalla: p, Descriptor: Obtener(p.GetType())))
            .Where(x => x.Descriptor is { } d && d.GrupoAdmin == grupo)
            .OrderBy(x => x.Descriptor!.OrdenMenu)
            .Select(x => x.Pantalla)];

    /// <summary>Filtra y ordena pantallas autorizadas pertenecientes a una sección de portada.</summary>
    public static IReadOnlyList<IPantalla> FiltrarPorSeccion(
        IEnumerable<IPantalla> pantallas,
        string seccion) =>
        [.. pantallas
            .Select(p => (Pantalla: p, Descriptor: Obtener(p.GetType())))
            .Where(x => x.Descriptor is { } d && string.Equals(d.Seccion, seccion, StringComparison.Ordinal))
            .OrderBy(x => x.Descriptor!.OrdenMenu)
            .Select(x => x.Pantalla)];

    private static bool EvaluarDefecto(ContextoSesionCliente sesion, IPantalla pantalla) =>
        pantalla.Permisos.Count == 0 || sesion.TieneAccesoOperativoOLectura(pantalla.Permisos);
}
