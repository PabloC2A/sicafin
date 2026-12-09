using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.Credito;


namespace SICAFIN.Aplicacion.Puertos.Credito;

/// <summary>Datos inmutables de la intención financiera de un desembolso con doble firma (<c>aud_intencion_financiera</c>, <c>SCRUM-73</c>).</summary>
public sealed record IntencionFinancieraDesembolsoEntrada(
    Guid IntencionFinancieraId,
    int Version,
    string TipoOperacion,
    Guid CreditoId,
    Guid CuentaAhorroId,
    long MontoCentavos,
    Guid? TurnoId,
    DateOnly FechaOperativa,
    Guid SolicitanteId,
    string PayloadCanonicoJson,
    string HuellaIntencion,
    DateTimeOffset CreadaEnUtc);

/// <summary>Datos de creación de una solicitud pendiente de doble firma para desembolso (<c>aud_solicitud_aprobacion</c>, <c>SCRUM-73</c>).</summary>
public sealed record SolicitudAprobacionDesembolsoEntrada(
    Guid SolicitudAprobacionId,
    string Operacion,
    string Tabla,
    string RegistroId,
    Guid SolicitanteId,
    DateTimeOffset FechaSolicitudUtc,
    Guid IntencionFinancieraId);

/// <summary>Contexto consolidado de una solicitud de aprobación y su intención inmutable (<c>SCRUM-73 CA-8</c>).</summary>
public sealed record SolicitudAprobacionDesembolsoContexto(
    Guid SolicitudAprobacionId,
    string Operacion,
    string Tabla,
    string RegistroId,
    Guid SolicitanteId,
    Guid? AprobadorId,
    string Estado,
    Guid? IntencionFinancieraId,
    string? TipoOperacionIntencion,
    Guid? CuentaIdIntencion,
    long? MontoCentavosIntencion,
    Guid? TurnoIdIntencion,
    DateOnly? FechaOperativaIntencion,
    Guid? SolicitanteIdIntencion,
    string? HuellaIntencion,
    bool Consumida);

/// <summary>
/// Puerto de persistencia transaccional para el desembolso de crédito, orden de pago institucional,
/// liberación de bloqueos de garantes y doble firma (<c>cre_desembolso</c>, <c>tes_movimiento_bancario</c>,
/// <c>aho_bloqueo_ahorro</c>; <c>SCRUM-73 / CU-D5.6</c>, <c>ADR-035</c>).
/// </summary>
public interface IDesembolsoCreditoRepositorio
{
    /// <summary>Obtiene el desembolso registrado para un crédito, o <c>null</c> si aún no fue desembolsado.</summary>
    Task<DesembolsoCredito?> ObtenerPorCreditoId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid creditoId,
        CancellationToken ct = default);

    /// <summary>Inserta la fila en <c>cre_desembolso</c> dentro de la unidad de trabajo activa.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        DesembolsoCredito desembolso,
        CancellationToken ct = default);

    /// <summary>Resuelve el identificador de un tipo de transacción en <c>tes_tipo_transaccion</c> por código exacto.</summary>
    Task<Guid?> ObtenerTipoTransaccionIdPorCodigo(
        ITransaccionUnidadDeTrabajo transaccion,
        string codigo,
        CancellationToken ct = default);

    /// <summary>Obtiene la regla de doble firma de un tipo de transacción.</summary>
    Task<(bool RequiereDobleFirma, Dinero MontoDobleFirma)?> ObtenerReglaDobleFirmaTipoTransaccion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid tipoId,
        CancellationToken ct = default);

    /// <summary>Lista los bloqueos vigentes asociados a un crédito en <c>aho_bloqueo_ahorro</c>.</summary>
    Task<IReadOnlyList<BloqueoAhorro>> ListarBloqueosVigentesPorCredito(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid creditoId,
        CancellationToken ct = default);

    /// <summary>Indica si la cuenta institucional existe en <c>tes_cuenta_institucional</c>.</summary>
    Task<bool> ExisteCuentaInstitucional(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cuentaInstitucionalId,
        CancellationToken ct = default);

    /// <summary>Inserta un movimiento bancario no en efectivo en <c>tes_movimiento_bancario</c> (<c>CA-4</c>).</summary>
    Task InsertarMovimientoBancario(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid movBancoId,
        string tipo,
        Guid cuentaInstitucionalId,
        Guid transaccionId,
        DateOnly fecha,
        Dinero valor,
        string referencia,
        CancellationToken ct = default);

    /// <summary>Persiste la intención inmutable en <c>aud_intencion_financiera</c> y su solicitud pendiente en <c>aud_solicitud_aprobacion</c>.</summary>
    Task RegistrarIntencionYSolicitudAprobacion(
        ITransaccionUnidadDeTrabajo transaccion,
        IntencionFinancieraDesembolsoEntrada intencion,
        SolicitudAprobacionDesembolsoEntrada solicitud,
        CancellationToken ct = default);

    /// <summary>Obtiene una solicitud de aprobación con su intención financiera inmutable y estado de consumo.</summary>
    Task<SolicitudAprobacionDesembolsoContexto?> ObtenerSolicitudAprobacion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid solicitudAprobacionId,
        CancellationToken ct = default);

    /// <summary>Registra el bloqueo de encaje de crédito en <c>aho_bloqueo_ahorro</c> y actualiza <c>saldo_bloqueado</c>.</summary>
    Task RegistrarBloqueoEncaje(
        ITransaccionUnidadDeTrabajo transaccion,
        BloqueoAhorro bloqueo,
        CuentaAhorro cuentaAhorro,
        CancellationToken ct = default);
}
