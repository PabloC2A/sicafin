using SICAFIN.Dominio.Contabilidad;

namespace SICAFIN.Aplicacion.Puertos.Contabilidad;

/// <summary>
/// Puerto de persistencia para la corrección de asientos contables: anulación de borradores y
/// generación/aprobación de reversos en espejo.
/// </summary>
public interface IAsientoCorreccionRepositorio
{
    /// <summary>Carga un asiento contable y sus partidas por identificador.</summary>
    Task<AsientoContable?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid asientoId,
        CancellationToken ct = default);

    /// <summary>Obtiene el identificador del asiento de reverso existente para un asiento original, si existe.</summary>
    Task<Guid?> ObtenerReversoPorAsientoOriginalId(
        ITransaccionUnidadDeTrabajo tx,
        Guid asientoOriginalId,
        CancellationToken ct = default);

    /// <summary>Indica si el asiento está vinculado directamente a un registro operativo en <c>tes_transaccion</c>.</summary>
    Task<bool> TieneTransaccionTesoreriaVinculada(
        ITransaccionUnidadDeTrabajo tx,
        Guid asientoId,
        CancellationToken ct = default);

    /// <summary>Obtiene la fecha operativa actualmente abierta en <c>reg_fecha_operativa</c>.</summary>
    Task<DateOnly?> ObtenerFechaOperativaAbierta(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default);

    /// <summary>Obtiene el periodo contable por identificador.</summary>
    Task<PeriodoContableManualDatos?> ObtenerPeriodoPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid periodoContableId,
        CancellationToken ct = default);

    /// <summary>Obtiene el periodo contable correspondiente al año y mes de <paramref name="fecha"/>.</summary>
    Task<PeriodoContableManualDatos?> ObtenerPeriodoPorFecha(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fecha,
        CancellationToken ct = default);

    /// <summary>Genera el siguiente número consecutivo de asiento contable.</summary>
    Task<string> GenerarSiguienteNumeroAsiento(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fecha,
        CancellationToken ct = default);

    /// <summary>Marca un asiento en borrador como <c>ANULADO</c>.</summary>
    Task Anular(
        ITransaccionUnidadDeTrabajo tx,
        Guid asientoId,
        CancellationToken ct = default);

    /// <summary>Inserta la cabecera de un asiento borrador (incluido reverso) y sus partidas en <c>con_asiento_detalle</c>.</summary>
    Task InsertarBorradorYDetalles(
        ITransaccionUnidadDeTrabajo tx,
        AsientoContable asiento,
        CancellationToken ct = default);

    /// <summary>Marca un asiento en borrador como <c>APROBADO</c> registrando el aprobador.</summary>
    Task Aprobar(
        ITransaccionUnidadDeTrabajo tx,
        Guid asientoId,
        Guid aprobadoPor,
        CancellationToken ct = default);

    /// <summary>Consulta el parámetro institucional <c>reg_institucion.exige_aprobacion_asiento</c> (<c>R-05</c>).</summary>
    Task<bool> InstitucionExigeAprobacionAsiento(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default);

    /// <summary>
    /// Registra en <c>aud_bitacora_auditoria</c> (encadenada SHA-256) el motivo de anulación de un borrador.
    /// </summary>
    Task RegistrarAnulacionEnBitacora(
        ITransaccionUnidadDeTrabajo tx,
        Guid asientoId,
        Guid usuarioId,
        DateTimeOffset fechaHoraUtc,
        string motivo,
        CancellationToken ct = default);

    /// <summary>
    /// Registra en <c>aud_bitacora_auditoria</c> (encadenada SHA-256) la excepción <c>R-05</c> cuando
    /// la institución no exige segunda persona para aprobar un asiento manual o reverso.
    /// </summary>
    Task RegistrarExcepcionAprobacionEnBitacora(
        ITransaccionUnidadDeTrabajo tx,
        Guid asientoId,
        Guid usuarioId,
        DateOnly fechaAsiento,
        DateTimeOffset fechaHoraUtc,
        string justificacion,
        CancellationToken ct = default);
}
