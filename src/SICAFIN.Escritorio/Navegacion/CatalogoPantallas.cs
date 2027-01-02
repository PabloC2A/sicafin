using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Navegacion;

/// <summary>
/// Construye el catálogo de pantallas mediante fábricas explícitas y tipadas.
///</summary>
public sealed class CatalogoPantallas
{
    private readonly IReadOnlyList<IPantalla> _pantallas;

    /// <summary>Construye un catálogo explícito a partir de las pantallas suministradas.</summary>
    public CatalogoPantallas(IEnumerable<IPantalla> pantallas)
    {
        ArgumentNullException.ThrowIfNull(pantallas);
        _pantallas = pantallas
            .OrderBy(p => p.Modulo, StringComparer.Ordinal)
            .ThenBy(p => p.Titulo, StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>Construye el catálogo con fábricas tipadas y extensiones explícitas.</summary>
    public CatalogoPantallas(CanalServicio canal, params Func<CanalServicio, IPantalla>[] fabricasAdicionales)
    {
        ArgumentNullException.ThrowIfNull(canal);
        ArgumentNullException.ThrowIfNull(fabricasAdicionales);

        Func<CanalServicio, IPantalla>[] fabricas = [
            static canal => new PantallaAdministracionViewModel(canal),
            static canal => new PantallaAdmisionSocioViewModel(canal),
            static canal => new PantallaAdoptarResolucionViewModel(canal),
            static canal => new PantallaAlertasLavadoViewModel(canal),
            static canal => new PantallaAperturaAhorroViewModel(canal),
            static canal => new PantallaAsientosContablesViewModel(canal),
            static canal => new PantallaAuditoriasYHallazgosViewModel(canal),
            static canal => new PantallaAutorizacionesExternasViewModel(canal),
            static canal => new PantallaBajaSocioViewModel(canal),
            static canal => new PantallaBloqueosCuentaViewModel(canal),
            static canal => new PantallaCajasViewModel(canal),
            static canal => new PantallaCalendarioFeriadosViewModel(canal),
            static canal => new PantallaCalificacionYProvisionesViewModel(canal),
            static canal => new PantallaCanalesPagoViewModel(canal),
            static canal => new PantallaCapacidadesInstitucionalesViewModel(canal),
            static canal => new PantallaCargarCatalogoViewModel(canal),
            static canal => new PantallaCastigoCreditoViewModel(canal),
            static canal => new PantallaCatalogosExternosViewModel(canal),
            static canal => new PantallaCierresContablesViewModel(canal),
            static canal => new PantallaCobranzaYPrecancelacionViewModel(canal),
            static canal => new PantallaCobrosVentanillaViewModel(canal),
            static canal => new PantallaComiteYDesembolsoViewModel(canal),
            static canal => new PantallaConciliacionBancariaViewModel(canal),
            static canal => new PantallaConsentimientoViewModel(canal),
            static canal => new PantallaConsultarTraduccionViewModel(canal),
            static canal => new PantallaContabilidadViewModel(canal),
            static canal => new PantallaCrearRolViewModel(canal),
            static canal => new PantallaCuadreAuxiliaresViewModel(canal),
            static canal => new PantallaCuentasGrupoYCumplimientoViewModel(canal),
            static canal => new PantallaDebidaDiligenciaYLicitudViewModel(canal),
            static canal => new PantallaDerechosTitularViewModel(canal),
            static canal => new PantallaDignatariosYRequisitosViewModel(canal),
            static canal => new PantallaDivisionTerritorialViewModel(canal),
            static canal => new PantallaEmpleadosProveedoresViewModel(canal),
            static canal => new PantallaEntidadesYCuentasViewModel(canal),
            static canal => new PantallaEstadosFinancierosViewModel(canal),
            static canal => new PantallaEstructurasReporteViewModel(canal),
            static canal => new PantallaFactoresRiesgoViewModel(canal),
            static canal => new PantallaFichaSocioViewModel(canal),
            static canal => new PantallaGarantiasYGarantesViewModel(canal),
            static canal => new PantallaGestionDocumentalViewModel(canal),
            static canal => new PantallaHistorialAuditoriaViewModel(canal),
            static canal => new PantallaIncidentesSeguridadViewModel(canal),
            static canal => new PantallaInstitucionViewModel(canal),
            static canal => new PantallaIntegridadAuditoriaViewModel(canal),
            static canal => new PantallaInversionesViewModel(canal),
            static canal => new PantallaLiquidacionHaberesViewModel(canal),
            static canal => new PantallaListadoCreditoViewModel(canal),
            static canal => new PantallaListasControlViewModel(canal),
            static canal => new PantallaManualCreditoViewModel(canal),
            static canal => new PantallaMovimientosBovedaViewModel(canal),
            static canal => new PantallaMultasSociosViewModel(canal),
            static canal => new PantallaNominaViewModel(canal),
            static canal => new PantallaNormasYAlertasViewModel(canal),
            static canal => new PantallaNormativaViewModel(canal),
            static canal => new PantallaNotasDebitoCreditoViewModel(canal),
            static canal => new PantallaOficialYPlanPrevencionViewModel(canal),
            static canal => new PantallaOperacionesAhorroViewModel(canal),
            static canal => new PantallaOrdenesTesoreriaViewModel(canal),
            static canal => new PantallaParametrosInstitucionalesViewModel(canal),
            static canal => new PantallaParametrosNormativosViewModel(canal),
            static canal => new PantallaPlanesAccionAuditoriaViewModel(canal),
            static canal => new PantallaPoliticasRiesgoViewModel(canal),
            static canal => new PantallaPresupuestoViewModel(canal),
            static canal => new PantallaProcesosFinancierosViewModel(canal),
            static canal => new PantallaProductosCreditoViewModel(canal),
            static canal => new PantallaRecaudacionCompuestaViewModel(canal),
            static canal => new PantallaRegistroOrganoViewModel(canal),
            static canal => new PantallaRegistroSesionViewModel(canal),
            static canal => new PantallaReportesContablesViewModel(canal),
            static canal => new PantallaReportesResuViewModel(canal),
            static canal => new PantallaReportesRosViewModel(canal),
            static canal => new PantallaRevisionCarteraAuditoriaViewModel(canal),
            static canal => new PantallaSelladoYMigracionBaseViewModel(canal),
            static canal => new PantallaSenalesAlertaViewModel(canal),
            static canal => new PantallaSociosViewModel(canal),
            static canal => new PantallaSolicitudCreditoViewModel(canal),
            static canal => new PantallaSupervisionCajaViewModel(canal),
            static canal => new PantallaSuplenciaViewModel(canal),
            static canal => new PantallaTasasAlivioRequisitosViewModel(canal),
            static canal => new PantallaTiposTransaccionViewModel(canal),
            static canal => new PantallaTurnosCajaViewModel(canal),
            static canal => new PantallaUsuariosViewModel(canal),
            .. fabricasAdicionales,
        ];
        _pantallas = fabricas.Select(fabrica => fabrica(canal))
            .OrderBy(p => p.Modulo, StringComparer.Ordinal)
            .ThenBy(p => p.Titulo, StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>Pantallas registradas en el catálogo.</summary>
    public IReadOnlyList<IPantalla> Pantallas => _pantallas;
}
