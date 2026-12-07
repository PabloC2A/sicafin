using SICAFIN.Dominio.ContabilidadYNomina;

namespace SICAFIN.Aplicacion.Puertos.Contabilidad;

/// <summary>Datos de vigencia e imputabilidad de una cuenta contable (<c>con_plan_cuenta</c>).</summary>
public sealed record CuentaImputableDatos(
    Guid CuentaContableId,
    string Codigo,
    string Nombre,
    bool Movimiento,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta);

/// <summary>Datos del periodo contable requeridos para registrar asientos manuales (<c>con_periodo_contable</c>).</summary>
public sealed record PeriodoContableManualDatos(
    Guid PeriodoContableId,
    int Anio,
    int Mes,
    string Estado)
{
    /// <summary>Indica si el periodo se encuentra en estado <c>ABIERTO</c>.</summary>
    public bool Abierto => string.Equals(Estado, "ABIERTO", StringComparison.Ordinal);
}

/// <summary>
/// Puerto de persistencia para el flujo manual de asientos contables (<c>SCRUM-53</c>, <c>CU-D8.1</c>).
/// </summary>
public interface IAsientoManualRepositorio
{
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

    /// <summary>Obtiene las cuentas contables solicitadas indexadas por identificador.</summary>
    Task<IReadOnlyDictionary<Guid, CuentaImputableDatos>> ObtenerCuentasPorIds(
        ITransaccionUnidadDeTrabajo tx,
        IReadOnlyCollection<Guid> cuentasIds,
        CancellationToken ct = default);

    /// <summary>Consulta el parámetro institucional <c>reg_institucion.exige_aprobacion_asiento</c> (<c>R-05</c>).</summary>
    Task<bool> InstitucionExigeAprobacionAsiento(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default);

    /// <summary>Genera el siguiente número consecutivo de asiento contable.</summary>
    Task<string> GenerarSiguienteNumeroAsiento(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fecha,
        CancellationToken ct = default);

    /// <summary>Inserta la cabecera del asiento en estado <c>BORRADOR</c> y sus partidas en <c>con_asiento_detalle</c>.</summary>
    Task InsertarBorradorYDetalles(
        ITransaccionUnidadDeTrabajo tx,
        AsientoContable asiento,
        CancellationToken ct = default);

    /// <summary>Carga un asiento contable y sus líneas por identificador.</summary>
    Task<AsientoContable?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid asientoId,
        CancellationToken ct = default);

    /// <summary>Marca el asiento como <c>APROBADO</c> registrando el aprobador.</summary>
    Task Aprobar(
        ITransaccionUnidadDeTrabajo tx,
        Guid asientoId,
        Guid aprobadoPor,
        CancellationToken ct = default);

    /// <summary>
    /// Registra en <c>aud_bitacora_auditoria</c> (encadenada SHA-256) la excepción <c>R-05</c> cuando
    /// la institución no exige segunda persona para aprobar un asiento manual (<c>CA-4</c>).
    /// </summary>
    Task RegistrarExcepcionAprobacionEnBitacora(
        ITransaccionUnidadDeTrabajo tx,
        Guid asientoId,
        Guid usuarioId,
        DateOnly fechaAsiento,
        DateTimeOffset fechaHoraUtc,
        string justificacion,
        CancellationToken ct = default);

    /// <summary>
    /// Registra en <c>aud_bitacora_auditoria</c> (encadenada SHA-256) el rechazo de aprobación
    /// que devuelve el asiento en estado <c>BORRADOR</c> para su corrección (<c>CA-3</c>).
    /// </summary>
    Task RegistrarRechazoEnBitacora(
        ITransaccionUnidadDeTrabajo tx,
        Guid asientoId,
        Guid usuarioId,
        DateTimeOffset fechaHoraUtc,
        string motivo,
        CancellationToken ct = default);
}
