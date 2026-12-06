using SICAFIN.Dominio.CajaYTesoreria;

namespace SICAFIN.Aplicacion.Puertos.CajaYTesoreria;

/// <summary>Datos inmutables de la intención financiera para movimiento con bóveda (<c>aud_intencion_financiera</c>).</summary>
public sealed record IntencionFinancieraBovedaEntrada(
    Guid IntencionFinancieraId,
    int Version,
    string TipoOperacion,
    Guid CajaVentanillaId,
    Guid TipoTransaccionId,
    long MontoCentavos,
    Guid TurnoId,
    DateOnly FechaOperativa,
    Guid SolicitanteId,
    string PayloadCanonicoJson,
    string HuellaIntencion,
    DateTimeOffset CreadaEnUtc);

/// <summary>Datos de creación de una solicitud pendiente de doble firma (<c>aud_solicitud_aprobacion</c>).</summary>
public sealed record SolicitudAprobacionBovedaEntrada(
    Guid SolicitudAprobacionId,
    string Operacion,
    string Tabla,
    string RegistroId,
    Guid SolicitanteId,
    DateTimeOffset FechaSolicitudUtc,
    Guid IntencionFinancieraId);

/// <summary>Contexto consolidado de una solicitud de aprobación y su intención inmutable (<c>CU-D1.6</c> CA-5).</summary>
public sealed record SolicitudAprobacionBovedaContexto(
    Guid SolicitudAprobacionId,
    string Operacion,
    string Tabla,
    string RegistroId,
    Guid SolicitanteId,
    Guid? AprobadorId,
    string Estado,
    DateTimeOffset FechaSolicitudUtc,
    DateTimeOffset? FechaResolucionUtc,
    Guid? IntencionFinancieraId,
    string? TipoOperacionIntencion,
    Guid? CajaVentanillaIdIntencion,
    Guid? TipoTransaccionIdIntencion,
    long? MontoCentavosIntencion,
    Guid? TurnoIdIntencion,
    DateOnly? FechaOperativaIntencion,
    Guid? SolicitanteIdIntencion,
    string? HuellaIntencion,
    bool Consumida);

/// <summary>
/// Puerto de persistencia transaccional para movimientos de efectivo entre ventanilla y bóveda
/// (<c>tes_tipo_transaccion</c>, <c>tes_caja</c>, <c>tes_turno_caja</c>, <c>aud_solicitud_aprobacion</c>;
/// <c>SCRUM-49 / CU-D1.6</c>, <c>ADR-035</c>).
/// </summary>
public interface IMovimientoBovedaRepositorio
{
    /// <summary>Obtiene un tipo de transacción por su identificador.</summary>
    Task<TipoTransaccionDatos?> ObtenerTipoTransaccionPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid tipoId,
        CancellationToken ct = default);

    /// <summary>Obtiene un tipo de transacción por su código canónico en <c>tes_tipo_transaccion</c>.</summary>
    Task<TipoTransaccionDatos?> ObtenerTipoTransaccionPorCodigo(
        ITransaccionUnidadDeTrabajo transaccion,
        string codigo,
        CancellationToken ct = default);

    /// <summary>Obtiene la caja de tipo <c>FONDO</c> (bóveda) de la oficina indicada, si existe.</summary>
    Task<Caja?> ObtenerCajaFondoPorOficina(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid oficinaId,
        CancellationToken ct = default);

    /// <summary>Persiste la intención inmutable en <c>aud_intencion_financiera</c> y su solicitud pendiente en <c>aud_solicitud_aprobacion</c>.</summary>
    Task RegistrarIntencionYSolicitudAprobacion(
        ITransaccionUnidadDeTrabajo transaccion,
        IntencionFinancieraBovedaEntrada intencion,
        SolicitudAprobacionBovedaEntrada solicitud,
        CancellationToken ct = default);

    /// <summary>Obtiene una solicitud de aprobación con su intención financiera inmutable y estado de consumo en <c>tes_transaccion</c>.</summary>
    Task<SolicitudAprobacionBovedaContexto?> ObtenerSolicitudAprobacion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid solicitudAprobacionId,
        CancellationToken ct = default);

    /// <summary>
    /// Actualiza <c>tes_turno_caja.saldo_sistema</c> sumando <paramref name="deltaCentavos"/>
    /// (positivo en dotación, negativo en devolución) sobre el turno abierto.
    /// </summary>
    Task<bool> ActualizarSaldoSistemaTurno(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid turnoId,
        long deltaCentavos,
        CancellationToken ct = default);
}
