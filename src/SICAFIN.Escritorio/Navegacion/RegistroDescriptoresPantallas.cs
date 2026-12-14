using System.Collections.Frozen;
using Material.Icons;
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
            (s, _) => s.PuedeOperar(s.EsSecretario, "d3.registrar_persona")
                || PantallaSociosViewModel.SesionPuedeConsultarPadron(s)
                || s.PuedeOperar(s.EsSecretario, "d3.admitir_socio")
                || s.PuedeOperar(s.EsSecretario, "d3.dar_de_baja_socio")
                || s.PuedeOperar(s.EsSecretario || s.EsCajero, "d3.liquidar_haberes"),
            OrdenAccesoRapido: 5, TituloAccesoRapido: "Personas y socios"),
        new(typeof(PantallaConsentimientoViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Socios", 1, MaterialIconKind.ShieldCheckOutline,
            EvaluarDefecto),
        new(typeof(PantallaEmpleadosProveedoresViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Socios", 4, MaterialIconKind.BadgeAccountOutline,
            (s, p) => s.PuedeOperarPantalla(s.EsSecretario, p)),

        // ---------- Institución · Ahorros ----------
        new(typeof(PantallaAperturaAhorroViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Ahorros", 2, MaterialIconKind.PiggyBankOutline,
            (s, p) => s.PuedeOperarPantalla(s.EsSecretario, p)),
        new(typeof(PantallaBloqueosCuentaViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Ahorros", 3, MaterialIconKind.ShieldLockOutline,
            (s, p) => s.PuedeOperarPantalla(s.EsRepresentante, p)),
        new(typeof(PantallaOperacionesAhorroViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Ahorros", 11, MaterialIconKind.SwapHorizontal,
            (s, _) => s.PuedeOperar(s.EsCajero, "d1.depositar_ahorro")
                || s.PuedeOperar(s.EsCajero, "d1.retirar_ahorro")
                || s.PuedeOperar(s.EsCajero, "d1.transferir_entre_cuentas"),
            OrdenAccesoRapido: 4, TituloAccesoRapido: "Depósitos y retiros"),

        // ---------- Institución · Caja y ventanilla ----------
        new(typeof(PantallaTurnosCajaViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Caja y ventanilla", 10, MaterialIconKind.CashRegister,
            (s, _) => s.PuedeOperar(s.EsCajero, "d1.abrir_turno")
                || s.PuedeOperar(s.EsCajero, "d1.cerrar_turno_con_arqueo"),
            OrdenAccesoRapido: 0, TituloAccesoRapido: "Turnos de caja"),
        new(typeof(PantallaCobrosVentanillaViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Caja y ventanilla", 12, MaterialIconKind.CashCheck,
            (s, _) => s.PuedeOperar(s.EsCajero, "d1.cobrar_cuota_de_credito")
                || s.PuedeOperar(s.EsCajero, "d1.cobrar_cargo_del_socio"),
            OrdenAccesoRapido: 1, TituloAccesoRapido: "Cobros de ventanilla"),
        new(typeof(PantallaMovimientosBovedaViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Caja y ventanilla", 13, MaterialIconKind.SafeSquareOutline,
            (s, p) => s.PuedeOperarPantalla(s.EsCajero, p)),
        new(typeof(PantallaSupervisionCajaViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Caja y ventanilla", 14, MaterialIconKind.ShieldAccountOutline,
            (s, _) => s.PuedeOperar(s.EsSupervisor, "d2.aprobar_operacion_con_doble_firma")
                || s.PuedeOperar(s.EsSupervisor, "d2.hacer_arqueo_sorpresivo")
                || (!s.EsAuditor && s.TienePermiso("d2.revertir_transaccion"))
                || (!s.EsAuditor && s.TienePermiso("d2.anular_desembolso"))),

        // ---------- Institución · Créditos ----------
        new(typeof(PantallaSolicitudCreditoViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Créditos", 15, MaterialIconKind.FileDocumentOutline,
            (s, _) => s.PuedeOperar(s.EsOficialCredito, "d5.recibir_solicitud_de_credito")
                || s.PuedeOperar(s.EsOficialCredito, "d5.completar_expediente_de_credito")
                || s.PuedeOperar(s.EsOficialCredito, "d5.analizar_capacidad_de_pago"),
            OrdenAccesoRapido: 2, TituloAccesoRapido: "Solicitud de crédito"),
        new(typeof(PantallaComiteYDesembolsoViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Créditos", 16, MaterialIconKind.CashCheck,
            (s, _) => s.PuedeOperar(s.EsOficialCredito, "d5.resolver_solicitud_en_comite")
                || s.PuedeOperar(s.EsOficialCredito, "d5.conceder_credito")
                || s.PuedeOperar(s.EsOficialCredito, "d5.desembolsar_credito")),
        new(typeof(PantallaGarantiasYGarantesViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Créditos", 17, MaterialIconKind.ShieldLockOutline,
            (s, _) => s.PuedeOperar(s.EsOficialCredito, "d6.registrar_garantia")),
        new(typeof(PantallaCobranzaYPrecancelacionViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Créditos", 18, MaterialIconKind.CalendarCheckOutline,
            (s, _) => s.EsAuditor
                || s.PuedeOperar(s.EsOficialCredito, "d6.gestionar_cobranza")
                || s.PuedeOperar(s.EsOficialCredito || s.EsCajero, "d6.precancelar_credito"),
            OrdenAccesoRapido: 3, TituloAccesoRapido: "Cobranza y mora"),

        // ---------- Institución · Gobierno ----------
        new(typeof(PantallaRegistroOrganoViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Gobierno", 20, MaterialIconKind.OfficeBuildingOutline,
            (s, p) => s.PuedeOperarPantalla(s.EsSecretario, p)),
        new(typeof(PantallaRegistroSesionViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Gobierno", 21, MaterialIconKind.CalendarCheckOutline,
            (s, p) => s.PuedeOperarPantalla(s.EsSecretario, p)),
        new(typeof(PantallaAdoptarResolucionViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Gobierno", 22, MaterialIconKind.FileDocumentOutline,
            (s, p) => s.PuedeOperarPantalla(s.EsSecretario, p)),
        new(typeof(PantallaDignatariosYRequisitosViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Gobierno", 23, MaterialIconKind.BadgeAccountOutline,
            (s, p) => s.PuedeOperarPantalla(s.EsSecretario, p)),
        new(typeof(PantallaMultasSociosViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Gobierno", 24, MaterialIconKind.CashCheck,
            (s, p) => s.PuedeOperarPantalla(s.EsSecretario, p)),

        // ---------- Institución · Cumplimiento ----------
        new(typeof(PantallaDebidaDiligenciaYLicitudViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Cumplimiento", 30, MaterialIconKind.ShieldCheckOutline,
            (s, p) => s.PuedeOperarPantalla(s.EsOficialCumplimiento, p)),
        new(typeof(PantallaAlertasLavadoViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Cumplimiento", 31, MaterialIconKind.ShieldCheckOutline,
            (s, p) => s.PuedeOperarOAuditarPantalla(s.EsOficialCumplimiento, p),
            OrdenAccesoRapido: 8, TituloAccesoRapido: "Alertas de lavado"),
        new(typeof(PantallaReportesRosViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Cumplimiento", 32, MaterialIconKind.FileDocumentOutline,
            (s, p) => s.PuedeOperarOAuditarPantalla(s.EsOficialCumplimiento, p)),
        new(typeof(PantallaReportesResuViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Cumplimiento", 33, MaterialIconKind.FileDocumentOutline,
            (s, p) => s.PuedeOperarOAuditarPantalla(s.EsOficialCumplimiento, p)),
        new(typeof(PantallaOficialYPlanPrevencionViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Cumplimiento", 34, MaterialIconKind.BadgeAccountOutline,
            (s, p) => s.PuedeOperarOAuditarPantalla(s.EsOficialCumplimiento, p)),

        // ---------- Institución · Privacidad y seguridad ----------
        new(typeof(PantallaDerechosTitularViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Privacidad y seguridad", 40, MaterialIconKind.ShieldLockOutline,
            (s, p) => s.PuedeOperarPantalla(s.EsAdministrador, p)),
        new(typeof(PantallaIncidentesSeguridadViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Privacidad y seguridad", 41, MaterialIconKind.ShieldLockOutline,
            (s, p) => s.PuedeOperarOAuditarPantalla(s.EsAdministrador, p)),

        // ---------- Institución · Auditoría interna ----------
        new(typeof(PantallaAuditoriasYHallazgosViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Auditoría interna", 50, MaterialIconKind.ScaleBalance,
            (s, _) => s.EsAuditorExclusivo,
            OrdenAccesoRapido: 9, TituloAccesoRapido: "Auditorías y hallazgos"),
        new(typeof(PantallaPlanesAccionAuditoriaViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Auditoría interna", 51, MaterialIconKind.ScaleBalance,
            (s, p) => s.EsAuditorExclusivo && s.TieneAlgunPermiso(p.Permisos)),
        new(typeof(PantallaIntegridadAuditoriaViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Auditoría interna", 52, MaterialIconKind.ScaleBalance,
            (s, p) => s.EsAuditorExclusivo && s.TieneAlgunPermiso(p.Permisos)),
        new(typeof(PantallaRevisionCarteraAuditoriaViewModel), ModuloMenuSuperior.Institucion, GrupoAdministracion.Ninguno, "Auditoría interna", 53, MaterialIconKind.ScaleBalance,
            (s, p) => s.EsAuditorExclusivo && s.TieneAlgunPermiso(p.Permisos)),

        // ---------- Contabilidad · Registro y cierre ----------
        new(typeof(PantallaContabilidadViewModel), ModuloMenuSuperior.Contabilidad, GrupoAdministracion.Ninguno, "Registro y cierre", 0, MaterialIconKind.BookSearchOutline,
            (s, p) => s.PuedeOperarPantalla(s.EsContador, p)),
        new(typeof(PantallaAsientosContablesViewModel), ModuloMenuSuperior.Contabilidad, GrupoAdministracion.Ninguno, "Registro y cierre", 1, MaterialIconKind.FileDocumentOutline,
            (s, _) => s.PuedeOperar(s.EsContador, "d8.registrar_asiento_manual")
                || s.PuedeOperar(s.EsContador, "d8.corregir_asiento"),
            OrdenAccesoRapido: 6, TituloAccesoRapido: "Asientos contables"),
        new(typeof(PantallaCuadreAuxiliaresViewModel), ModuloMenuSuperior.Contabilidad, GrupoAdministracion.Ninguno, "Registro y cierre", 2, MaterialIconKind.ScaleBalance,
            (s, _) => s.PuedeOperar(s.EsContador, "d8.cuadrar_auxiliares_con_la_contabilidad")),
        new(typeof(PantallaCierresContablesViewModel), ModuloMenuSuperior.Contabilidad, GrupoAdministracion.Ninguno, "Registro y cierre", 3, MaterialIconKind.CalendarCheckOutline,
            (s, _) => s.PuedeOperar(s.EsContador, "d8.cerrar_periodo_contable")
                || s.PuedeOperar(s.EsContador, "d8.cerrar_ejercicio_y_abrir_el_siguiente")),
        new(typeof(PantallaNominaViewModel), ModuloMenuSuperior.Contabilidad, GrupoAdministracion.Ninguno, "Registro y cierre", 4, MaterialIconKind.AccountGroupOutline,
            (s, _) => s.PuedeOperar(s.EsContador, "d8.liquidar_rol_de_pagos")),
        new(typeof(PantallaPresupuestoViewModel), ModuloMenuSuperior.Contabilidad, GrupoAdministracion.Ninguno, "Registro y cierre", 5, MaterialIconKind.ChartLine,
            (s, _) => s.PuedeOperar(s.EsContador, "d8.elaborar_presupuesto_y_seguir_su_ejecucion")),
        new(typeof(PantallaNotasDebitoCreditoViewModel), ModuloMenuSuperior.Contabilidad, GrupoAdministracion.Ninguno, "Registro y cierre", 6, MaterialIconKind.SwapHorizontal,
            (s, _) => s.PuedeOperar(s.EsContador, "d8.registrar_nota_de_debito_o_de_credito")),

        // ---------- Contabilidad · Tesorería ----------
        new(typeof(PantallaEntidadesYCuentasViewModel), ModuloMenuSuperior.Contabilidad, GrupoAdministracion.Ninguno, "Tesorería", 10, MaterialIconKind.BankOutline,
            (s, _) => s.PuedeOperar(s.EsContador, "d9.conciliar_cuenta_bancaria")),
        new(typeof(PantallaConciliacionBancariaViewModel), ModuloMenuSuperior.Contabilidad, GrupoAdministracion.Ninguno, "Tesorería", 11, MaterialIconKind.CashCheck,
            (s, _) => s.PuedeOperar(s.EsContador, "d9.conciliar_cuenta_bancaria")),
        new(typeof(PantallaInversionesViewModel), ModuloMenuSuperior.Contabilidad, GrupoAdministracion.Ninguno, "Tesorería", 12, MaterialIconKind.SafeSquareOutline,
            (s, _) => s.PuedeOperar(s.EsContador, "d9.registrar_inversion")),
        new(typeof(PantallaOrdenesTesoreriaViewModel), ModuloMenuSuperior.Contabilidad, GrupoAdministracion.Ninguno, "Tesorería", 13, MaterialIconKind.CashRegister,
            (s, _) => s.PuedeOperar(s.EsCajero, "d9.registrar_orden_de_pago")
                || s.PuedeOperar(s.EsCajero, "d9.registrar_orden_de_ingreso")),

        // ---------- Contabilidad · Riesgo de cartera ----------
        new(typeof(PantallaCalificacionYProvisionesViewModel), ModuloMenuSuperior.Contabilidad, GrupoAdministracion.Ninguno, "Riesgo de cartera", 20, MaterialIconKind.ShieldCheckOutline,
            (s, _) => s.PuedeOperar(s.EsContador, "d7.calificar_y_provisionar_cartera")
                || s.PuedeOperar(s.EsContador, "d7.calificar_otros_activos_de_riesgo")
                || s.PuedeOperar(s.EsContador, "d7.elaborar_informe_de_calificacion")),
        new(typeof(PantallaCastigoCreditoViewModel), ModuloMenuSuperior.Contabilidad, GrupoAdministracion.Ninguno, "Riesgo de cartera", 21, MaterialIconKind.ShieldLockOutline,
            (s, _) => s.PuedeOperar(s.EsContador, "d7.castigar_credito")),

        // ---------- Reportes ----------
        new(typeof(PantallaReportesContablesViewModel), ModuloMenuSuperior.Reportes, GrupoAdministracion.Ninguno, "Reportes", 0, MaterialIconKind.FileDocumentOutline,
            (s, _) => s.TienePermiso("d10.consultar_reportes_contables_basicos")
                || s.TienePermiso("d10.consultar_otros_reportes_contables")
                || (!s.EsAuditor && s.TienePermiso("d10.emitir_estados_financieros"))
                || s.PuedeOperar(s.EsContador, "d8.mantener_plan_de_cuentas_y_matriz_contable"),
            OrdenAccesoRapido: 7, TituloAccesoRapido: "Reportes contables"),
        new(typeof(PantallaEstadosFinancierosViewModel), ModuloMenuSuperior.Reportes, GrupoAdministracion.Ninguno, "Reportes", 1, MaterialIconKind.BookSearchOutline,
            (s, _) => !s.EsAuditor && s.TienePermiso("d10.emitir_estados_financieros")),
        new(typeof(PantallaEstructurasReporteViewModel), ModuloMenuSuperior.Reportes, GrupoAdministracion.Ninguno, "Reportes", 2, MaterialIconKind.UploadOutline,
            (s, _) => s.EsAuditor
                || s.EsContador
                || (!s.EsAuditor && s.TienePermiso("d10.configurar_estructuras_de_reporte"))
                || (!s.EsAuditor && s.TienePermiso("d10.generar_estructura_y_registrar_su_envio_manual"))),

        // ---------- Administración · Seguridad ----------
        new(typeof(PantallaUsuariosViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Seguridad, "Usuarios", 0, MaterialIconKind.AccountGroupOutline,
            (s, p) => s.EsAdministrador || (!s.EsAuditor && s.TieneAlgunPermiso(p.Permisos))),
        new(typeof(PantallaCrearRolViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Seguridad, "Usuarios", 1, MaterialIconKind.ShieldAccountOutline,
            (s, p) => s.EsAdministrador || (!s.EsAuditor && s.TieneAlgunPermiso(p.Permisos))),
        new(typeof(PantallaSuplenciaViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Seguridad, "Usuarios", 2, MaterialIconKind.CalendarCheckOutline,
            (s, _) => s.EsRepresentante || s.EsAdministrador),

        // ---------- Administración · Organización ----------
        new(typeof(PantallaInstitucionViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Organizacion, "Organización", 0, MaterialIconKind.OfficeBuildingOutline,
            EvaluarDefecto),
        new(typeof(PantallaCajasViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Organizacion, "Organización", 1, MaterialIconKind.CashRegister,
            (s, p) => s.PuedeOperarPantalla(s.EsAdministrador, p)),
        new(typeof(PantallaDivisionTerritorialViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Organizacion, "Organización", 2, MaterialIconKind.CogOutline,
            (s, p) => s.PuedeOperarPantalla(s.EsAdministrador, p)),

        // ---------- Administración · Sistema y Catálogos ----------
        new(typeof(PantallaTiposTransaccionViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Sistema, "Sistema", 1, MaterialIconKind.SwapHorizontal,
            (s, p) => s.PuedeOperarPantalla(s.EsAdministrador, p)),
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
        new(typeof(PantallaParametrosYFeriadosViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Sistema, "Sistema", 8, MaterialIconKind.CogOutline,
            (s, p) => s.PuedeOperarOAuditarPantalla(s.EsRepresentante, p)),
        new(typeof(PantallaPoliticasRiesgoViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Sistema, "Sistema", 9, MaterialIconKind.ShieldCheckOutline,
            (s, p) => s.PuedeOperarPantalla(s.EsRepresentante, p)),
        new(typeof(PantallaNormasYAlertasViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Sistema, "Sistema", 10, MaterialIconKind.ShieldCheckOutline,
            (s, p) => s.PuedeOperarPantalla(s.EsRepresentante, p)),
        new(typeof(PantallaOperacionTecnicaViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Sistema, "Sistema", 11, MaterialIconKind.CogOutline,
            (s, p) => s.PuedeOperarPantalla(s.EsAdministrador, p)),

        // ---------- Administración · Productos ----------
        new(typeof(PantallaNormativaViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Productos, "Productos", 0, MaterialIconKind.PiggyBankOutline,
            EvaluarDefecto),
        new(typeof(PantallaProductosCreditoViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Productos, "Productos", 1, MaterialIconKind.PiggyBankOutline,
            (s, p) => s.PuedeOperarPantalla(s.EsRepresentante, p)),
        new(typeof(PantallaCanalesPagoViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Productos, "Productos", 2, MaterialIconKind.CashCheck,
            (s, p) => s.PuedeOperarOAuditarPantalla(s.EsRepresentante, p)),
        new(typeof(PantallaManualCreditoViewModel), ModuloMenuSuperior.Administracion, GrupoAdministracion.Productos, "Productos", 3, MaterialIconKind.FileDocumentOutline,
            (s, p) => s.PuedeOperarPantalla(s.EsRepresentante, p)),
    ];

    private static readonly FrozenDictionary<Type, DescriptorPantalla> PorTipo =
        Lista.ToFrozenDictionary(d => d.TipoPantalla);

    private static readonly DescriptorPantalla[] AccesosRapidosOrdenados =
        [.. Lista.Where(d => d.OrdenAccesoRapido.HasValue).OrderBy(d => d.OrdenAccesoRapido!.Value)];

    /// <summary>Descriptores ordenados elegibles para los accesos frecuentes de la barra lateral.</summary>
    public static IReadOnlyList<DescriptorPantalla> AccesosRapidos => AccesosRapidosOrdenados;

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
        (pantalla is not PantallaEscrituraViewModel { RolRequerido: { } rol } || sesion.TieneRol(rol))
        && (pantalla.Permisos.Count == 0 || sesion.TieneAlgunPermiso(pantalla.Permisos));
}
