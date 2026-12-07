using SICAFIN.Dominio.CajaYTesoreria;

namespace SICAFIN.Aplicacion.Puertos.CajaYTesoreria;

/// <summary>
/// Puerto de persistencia de la raíz de agregado <see cref="ArqueoCaja"/> y su detalle por
/// denominación (<c>tes_arqueo_caja</c>, <c>tes_arqueo_detalle</c>; <c>SCRUM-48</c>, <c>ADR-035</c>).
/// </summary>
public interface IArqueoCajaRepositorio
{
    /// <summary>Inserta el arqueo de caja y sus renglones de denominación dentro de la transacción activa.</summary>
    Task Insertar(ITransaccionUnidadDeTrabajo transaccion, ArqueoCaja arqueo, CancellationToken ct = default);

    /// <summary>Obtiene un arqueo con su detalle por identificador dentro de la transacción activa.</summary>
    Task<ArqueoCaja?> ObtenerPorId(ITransaccionUnidadDeTrabajo transaccion, Guid arqueoId, CancellationToken ct = default);

    /// <summary>Verifica si existe la política de retención documental en <c>aud_politica_retencion</c>.</summary>
    Task<bool> PoliticaRetencionExiste(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid politicaRetencionId,
        CancellationToken ct = default);

    /// <summary>
    /// Registra en <c>aud_bitacora_auditoria</c> (encadenada SHA-256) la excepción <c>R-05</c> cuando
    /// la institución no exige testigo en el arqueo de cierre (<c>CA-3</c>).
    /// </summary>
    Task RegistrarExcepcionSinTestigoEnBitacora(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid arqueoId,
        Guid usuarioId,
        DateOnly fechaOperativa,
        DateTimeOffset fechaHoraUtc,
        string justificacion,
        CancellationToken ct = default);

    /// <summary>
    /// Vincula en <c>tes_arqueo_caja.asiento_id</c> el asiento contable aprobado que regulariza la
    /// diferencia del arqueo (<c>SCRUM-53</c>).
    /// </summary>
    Task VincularAsiento(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid arqueoId,
        Guid asientoId,
        CancellationToken ct = default);
}
