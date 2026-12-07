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

    public void Limpiar()
    {
        TurnoActivoId = null;
        CajaActivaId = null;
        UltimoSocioId = null;
        UltimaCuentaAhorroId = null;
        UltimoNumeroCuenta = null;
        UltimaLiquidacionId = null;
        UltimaSolicitudAprobacionId = null;
    }
}
