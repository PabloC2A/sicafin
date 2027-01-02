using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Navegacion;

namespace SICAFIN.Escritorio.Servicios;

/// <summary>
/// Contexto operativo volátil de la sesión autenticada para enlazar flujos consecutivos
/// entre pantallas sin almacenar ni inventar datos en el cliente.
///</summary>
internal sealed class EstadoOperativoSesion
{
    private IntencionSocios? _intencionSocios;

    public void PrepararIntencionSocios(IntencionSocios? intencion) => _intencionSocios = intencion;

    public IntencionSocios? TomarIntencionSocios(DestinoSocios destino)
    {
        var intencion = _intencionSocios;
        _intencionSocios = null;
        return intencion?.Destino == destino ? intencion : null;
    }

    public string? TurnoActivoId { get; set; }
    public string? CajaActivaId { get; set; }
    public string? UltimoSocioId { get; set; }
    public string? UltimaCuentaAhorroId { get; set; }
    public string? UltimoNumeroCuenta { get; set; }
    public string? UltimaLiquidacionId { get; set; }
    public string? SocioDeUltimaLiquidacionId { get; set; }
    public OpcionBusquedaSocio? SocioAdmitidoReciente { get; set; }
    public string? SocioConBajaRecienteId { get; set; }
    public string? UltimaSolicitudAprobacionId { get; set; }
    public string? UltimaSolicitudCreditoId { get; set; }
    public string? UltimoCreditoId { get; set; }
    public string? UltimoNumeroOperacionCredito { get; set; }
    public string? UltimaGarantiaId { get; set; }
    public string? UltimoPeriodoContableId { get; set; }
    public string? UltimoEjercicioId { get; set; }
    public string? UltimoAsientoId { get; set; }
    public string? UltimoRolPagosId { get; set; }
    public string? UltimaEntidadSfnId { get; set; }
    public string? UltimaCuentaInstitucionalId { get; set; }
    public string? UltimaConciliacionId { get; set; }
    public string? UltimaInversionId { get; set; }
    public string? UltimoInformeCalificacionId { get; set; }
    public string? UltimoReporteEmitidoId { get; set; }
    public string? UltimoOrganoId { get; set; }
    public string? UltimaSesionOrganoId { get; set; }
    public string? UltimaResolucionOrganoId { get; set; }
    public string? UltimoDignatarioId { get; set; }
    public string? UltimaContraparteId { get; set; }
    public string? UltimaDiligenciaId { get; set; }
    public string? UltimaAlertaLavadoId { get; set; }
    public string? UltimoRosId { get; set; }
    public string? UltimoPlanPrevencionId { get; set; }
    public string? UltimaSolicitudDerechoId { get; set; }
    public string? UltimoIncidenteSeguridadId { get; set; }
    public string? UltimoAuditorId { get; set; }
    public string? UltimaAuditoriaId { get; set; }
    public string? UltimoHallazgoAuditoriaId { get; set; }
    public string? UltimoPlanAccionAuditoriaId { get; set; }
    public string? UltimaRevisionCarteraId { get; set; }
    public string? UltimoProductoCreditoId { get; set; }
    public string? UltimoSegmentoCreditoId { get; set; }
    public string? UltimaNormaId { get; set; }
    public string? UltimoArticuloNormaId { get; set; }
    public string? UltimoParametroNormativoId { get; set; }
    public string? UltimaMatrizCalificacionId { get; set; }
    public string? UltimaAlertaCumplimientoId { get; set; }

    public void Limpiar()
    {
        _intencionSocios = null;
        TurnoActivoId = null;
        CajaActivaId = null;
        UltimoSocioId = null;
        UltimaCuentaAhorroId = null;
        UltimoNumeroCuenta = null;
        UltimaLiquidacionId = null;
        SocioDeUltimaLiquidacionId = null;
        SocioAdmitidoReciente = null;
        SocioConBajaRecienteId = null;
        UltimaSolicitudAprobacionId = null;
        UltimaSolicitudCreditoId = null;
        UltimoCreditoId = null;
        UltimoNumeroOperacionCredito = null;
        UltimaGarantiaId = null;
        UltimoPeriodoContableId = null;
        UltimoEjercicioId = null;
        UltimoAsientoId = null;
        UltimoRolPagosId = null;
        UltimaEntidadSfnId = null;
        UltimaCuentaInstitucionalId = null;
        UltimaConciliacionId = null;
        UltimaInversionId = null;
        UltimoInformeCalificacionId = null;
        UltimoReporteEmitidoId = null;
        UltimoOrganoId = null;
        UltimaSesionOrganoId = null;
        UltimaResolucionOrganoId = null;
        UltimoDignatarioId = null;
        UltimaContraparteId = null;
        UltimaDiligenciaId = null;
        UltimaAlertaLavadoId = null;
        UltimoRosId = null;
        UltimoPlanPrevencionId = null;
        UltimaSolicitudDerechoId = null;
        UltimoIncidenteSeguridadId = null;
        UltimoAuditorId = null;
        UltimaAuditoriaId = null;
        UltimoHallazgoAuditoriaId = null;
        UltimoPlanAccionAuditoriaId = null;
        UltimaRevisionCarteraId = null;
        UltimoProductoCreditoId = null;
        UltimoSegmentoCreditoId = null;
        UltimaNormaId = null;
        UltimoArticuloNormaId = null;
        UltimoParametroNormativoId = null;
        UltimaMatrizCalificacionId = null;
        UltimaAlertaCumplimientoId = null;
    }
}
