namespace SICAFIN.Escritorio.Servicios;

/// <summary>
/// Contexto operativo volátil de la sesión autenticada para enlazar flujos consecutivos
/// entre pantallas sin almacenar ni inventar datos en el cliente.
/// </summary>
internal sealed class EstadoOperativoSesion
{
    public string? TurnoActivoId { get; set; }
    public string? CajaActivaId { get; set; }
    public string? UltimoSocioId { get; set; }
    public string? UltimaCuentaAhorroId { get; set; }
    public string? UltimoNumeroCuenta { get; set; }
    public string? UltimaLiquidacionId { get; set; }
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

    public void Limpiar()
    {
        TurnoActivoId = null;
        CajaActivaId = null;
        UltimoSocioId = null;
        UltimaCuentaAhorroId = null;
        UltimoNumeroCuenta = null;
        UltimaLiquidacionId = null;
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
    }
}
