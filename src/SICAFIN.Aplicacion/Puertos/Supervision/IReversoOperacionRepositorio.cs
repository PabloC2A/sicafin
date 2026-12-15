using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Credito;

namespace SICAFIN.Aplicacion.Puertos.Supervision;

/// <summary>Datos completos de una transacción cargada para reverso o compensación.</summary>
public sealed record TransaccionParaReversoDatos(
    Guid TransaccionId,
    string Comprobante,
    Guid? TurnoId,
    Guid TipoId,
    string CodigoTipo,
    string ModuloTipo,
    string NaturalezaTipo,
    bool AfectaEfectivo,
    bool PermitidaNorma,
    bool RequiereDobleFirma,
    long MontoDobleFirmaCentavos,
    Guid? SocioId,
    Guid? ProveedorId,
    string? DocumentoSoporte,
    DateOnly FechaContable,
    long ValorCentavos,
    string Estado,
    Guid? ReversaDeId,
    Guid AsientoId,
    bool TieneReversoRegistrado);

/// <summary>Datos de un movimiento de ahorro original sujeto a compensación por reverso.</summary>
public sealed record MovimientoAhorroOriginalDatos(
    Guid MovimientoId,
    Guid TransaccionId,
    Guid CuentaAhorroId,
    string EstadoCuenta,
    long SaldoContableCuentaCentavos,
    long SaldoBloqueadoCuentaCentavos,
    Guid VersionProductoId,
    string Naturaleza,
    long ValorCentavos,
    long SaldoResultanteOriginalCentavos,
    DateOnly FechaValor,
    long SecuenciaMovimiento,
    long SaldoMinimoContratoCentavos = 0L);

/// <summary>Datos de un movimiento de aportación patrimonial original sujeto a compensación por reverso.</summary>
public sealed record MovimientoAportacionOriginalDatos(
    Guid MovimientoId,
    Guid TransaccionId,
    Guid CuentaAportacionId,
    Guid VersionProductoId,
    long ValorNominalCentavos,
    string EstadoCuenta,
    long CapitalAportadoActualCentavos,
    string Naturaleza,
    long ValorCentavos,
    DateOnly FechaValor);

/// <summary>Datos de un movimiento de fondo institucional original sujeto a compensación por reverso.</summary>
public sealed record MovimientoFondoOriginalDatos(
    Guid MovimientoFondoId,
    Guid FondoId,
    Guid TransaccionId,
    Guid? SocioId,
    string TipoMovimiento,
    string Naturaleza,
    long ValorCentavos,
    long SaldoDisponibleFondoCentavos,
    DateOnly FechaValor);

/// <summary>Detalle de aplicación de una recaudación compuesta vinculada a una transacción.</summary>
public sealed record AplicacionRecaudacionOriginalDatos(
    Guid AplicacionId,
    Guid TransaccionId,
    Guid PoliticaCuotaId,
    Guid SocioId,
    string TipoDestino,
    Guid? DestinoId,
    long ValorCentavos);

/// <summary>Datos de un pago de crédito original y su estado actual.</summary>
public sealed record PagoCreditoOriginalDatos(
    Guid PagoId,
    Guid TransaccionId,
    Guid CreditoId,
    string EstadoCredito,
    long SaldoCapitalCreditoCentavos,
    long ValorPagoCentavos);

/// <summary>Detalle de imputación por cuota de un pago de crédito (<c>cre_pago_detalle</c>).</summary>
public sealed record DetallePagoCreditoDatos(
    Guid PagoDetalleId,
    Guid CuotaId,
    Guid? CargoId,
    string Componente,
    long ValorCentavos);

/// <summary>Fuente de fondeo registrada para un pago de crédito (<c>cre_pago_fuente</c>).</summary>
public sealed record FuentePagoCreditoDatos(
    Guid PagoFuenteId,
    string TipoFuente,
    Guid? CuentaAhorroId,
    Guid? CuentaInstitucionalId,
    long ValorCentavos);

/// <summary>Estado actual de una cuota de crédito para restaurarla tras revertir un pago (<c>cre_cuota_credito</c>).</summary>
public sealed record CuotaCreditoEstadoDatos(
    Guid CuotaId,
    Guid CreditoId,
    long Numero,
    DateOnly Vencimiento,
    long CapitalCentavos,
    long InteresCentavos,
    long CapitalPagadoCentavos,
    long InteresPagadoCentavos,
    string Estado);

/// <summary>Estado actual de un cargo al socio para restaurarlo tras revertir su cobro (<c>per_cargo_socio</c>).</summary>
public sealed record CargoSocioEstadoDatos(
    Guid CargoSocioId,
    Guid? SocioId,
    long ValorCentavos,
    long PagadoCentavos,
    string Estado);

/// <summary>Contexto de desembolso y crédito vigente para su anulación.</summary>
public sealed record DesembolsoParaAnulacionDatos(
    Guid DesembolsoId,
    Guid CreditoId,
    string NumeroOperacion,
    Guid SocioId,
    Guid ProductoId,
    Guid SegmentoId,
    string EstadoCredito,
    string EstadoCartera,
    long SaldoCapitalCentavos,
    Guid TransaccionDesembolsoId,
    Guid CuentaAhorroId,
    string EstadoCuentaAhorro,
    long SaldoContableCuentaCentavos,
    long SaldoBloqueadoCuentaCentavos,
    long ValorBrutoCentavos,
    long ValorNetoCentavos,
    DateOnly FechaDesembolso);

/// <summary>Bloqueo vigente de ahorro vinculado a un crédito como encaje o garantía (<c>aho_bloqueo_ahorro</c>).</summary>
public sealed record BloqueoGarantiaCreditoDatos(
    Guid BloqueoId,
    Guid CuentaAhorroId,
    string Tipo,
    long ValorCentavos,
    DateOnly Desde);

/// <summary>
/// Puerto de persistencia transaccional para compensación de reversos,
/// reverso de transacciones y anulación de desembolso.
/// </summary>
public interface IReversoOperacionRepositorio
{
    /// <summary>Obtiene una transacción con los metadatos de su tipo y si ya tiene reverso registrado.</summary>
    Task<TransaccionParaReversoDatos?> ObtenerTransaccionParaReverso(
        ITransaccionUnidadDeTrabajo tx,
        Guid transaccionId,
        CancellationToken ct = default);

    /// <summary>Obtiene un tipo de transacción por su código exacto (por ejemplo <c>ANULACION</c>).</summary>
    Task<TipoTransaccionDatos?> ObtenerTipoTransaccionPorCodigo(
        ITransaccionUnidadDeTrabajo tx,
        string codigo,
        CancellationToken ct = default);

    /// <summary>Inserta la transacción de reverso vinculada a <paramref name="reversaDeId"/> y su asiento espejo.</summary>
    Task InsertarTransaccionReverso(
        ITransaccionUnidadDeTrabajo tx,
        Guid transaccionId,
        string comprobante,
        Guid? turnoId,
        Guid tipoId,
        Guid? socioId,
        Guid? proveedorId,
        string? documentoSoporte,
        DateOnly fechaContable,
        DateTimeOffset fechaHoraRealUtc,
        long valorCentavos,
        Guid reversaDeId,
        string motivoReverso,
        Guid registradoPor,
        Guid? aprobadoPor,
        Guid asientoId,
        string hashRegistro,
        Guid? solicitudAprobacionId,
        CancellationToken ct = default);

    /// <summary>Marca una transacción original vigente como revertida (<c>estado = 'R'</c>).</summary>
    Task<bool> MarcarTransaccionOriginalRevertida(
        ITransaccionUnidadDeTrabajo tx,
        Guid transaccionOriginalId,
        CancellationToken ct = default);

    /// <summary>Ajusta el <c>saldo_sistema</c> de un turno abierto por efecto de efectivo (positivo o negativo).</summary>
    Task<bool> AjustarSaldoSistemaTurno(
        ITransaccionUnidadDeTrabajo tx,
        Guid turnoId,
        long deltaCentavos,
        CancellationToken ct = default);

    /// <summary>Lista los movimientos de ahorro registrados por la transacción original.</summary>
    Task<IReadOnlyList<MovimientoAhorroOriginalDatos>> ListarMovimientosAhorroDeTransaccion(
        ITransaccionUnidadDeTrabajo tx,
        Guid transaccionOriginalId,
        CancellationToken ct = default);

    /// <summary>Lista los movimientos de aportación patrimonial registrados por la transacción original.</summary>
    Task<IReadOnlyList<MovimientoAportacionOriginalDatos>> ListarMovimientosAportacionDeTransaccion(
        ITransaccionUnidadDeTrabajo tx,
        Guid transaccionOriginalId,
        CancellationToken ct = default);

    /// <summary>Inserta el movimiento compensatorio en <c>apo_movimiento_aportacion</c> y actualiza <c>apo_cuenta_aportacion</c>.</summary>
    Task RegistrarCompensacionAportacion(
        ITransaccionUnidadDeTrabajo tx,
        Guid movimientoCompensacionId,
        Guid transaccionReversoId,
        Guid movimientoOriginalId,
        Guid cuentaAportacionId,
        Guid versionProductoId,
        string naturalezaContraria,
        long valorCentavos,
        long nuevoCapitalCentavos,
        int nuevosCertificados,
        long nuevoRemanenteCentavos,
        DateOnly fechaValor,
        CancellationToken ct = default);

    /// <summary>Lista los movimientos de fondos institucionales registrados por la transacción original.</summary>
    Task<IReadOnlyList<MovimientoFondoOriginalDatos>> ListarMovimientosFondoDeTransaccion(
        ITransaccionUnidadDeTrabajo tx,
        Guid transaccionOriginalId,
        CancellationToken ct = default);

    /// <summary>Inserta el ajuste compensatorio en <c>fon_movimiento_fondo</c> y actualiza <c>fon_fondo_institucional.saldo_disponible</c>.</summary>
    Task RegistrarCompensacionFondo(
        ITransaccionUnidadDeTrabajo tx,
        Guid movimientoCompensacionId,
        Guid transaccionReversoId,
        Guid fondoId,
        Guid? socioId,
        string naturalezaContraria,
        long valorCentavos,
        long nuevoSaldoDisponibleCentavos,
        DateOnly fechaValor,
        CancellationToken ct = default);

    /// <summary>Lista las aplicaciones de recaudación compuesta registradas para la transacción original.</summary>
    Task<IReadOnlyList<AplicacionRecaudacionOriginalDatos>> ListarAplicacionesRecaudacionDeTransaccion(
        ITransaccionUnidadDeTrabajo tx,
        Guid transaccionOriginalId,
        CancellationToken ct = default);

    /// <summary>Obtiene el saldo vigente del último movimiento del contrato de ahorro.</summary>
    Task<long> ObtenerSaldoActualCuenta(
        ITransaccionUnidadDeTrabajo tx,
        Guid cuentaAhorroId,
        Guid versionProductoId,
        CancellationToken ct = default);

    /// <summary>Obtiene la siguiente secuencia de movimiento para una cuenta de ahorro.</summary>
    Task<long> ObtenerSiguienteSecuenciaMovimiento(
        ITransaccionUnidadDeTrabajo tx,
        Guid cuentaAhorroId,
        CancellationToken ct = default);

    /// <summary>Inserta un movimiento de ahorro (compensatorio o débito de anulación) y actualiza saldos.</summary>
    Task RegistrarMovimientoAhorroYActualizarSaldos(
        ITransaccionUnidadDeTrabajo tx,
        Guid movimientoId,
        Guid transaccionId,
        Guid cuentaAhorroId,
        Guid versionProductoId,
        string naturaleza,
        long valorCentavos,
        long saldoResultanteCentavos,
        long deltaSaldoContableCentavos,
        DateOnly fechaValor,
        long secuenciaMovimiento,
        Guid? revierteMovimientoId,
        CancellationToken ct = default);

    /// <summary>Obtiene el pago de crédito asociado a la transacción original, si existe.</summary>
    Task<PagoCreditoOriginalDatos?> ObtenerPagoCreditoPorTransaccion(
        ITransaccionUnidadDeTrabajo tx,
        Guid transaccionOriginalId,
        CancellationToken ct = default);

    /// <summary>Lista las imputaciones por cuota de un pago de crédito.</summary>
    Task<IReadOnlyList<DetallePagoCreditoDatos>> ListarDetallesPagoCredito(
        ITransaccionUnidadDeTrabajo tx,
        Guid pagoId,
        CancellationToken ct = default);

    /// <summary>Lista las fuentes de fondeo registradas para un pago de crédito.</summary>
    Task<IReadOnlyList<FuentePagoCreditoDatos>> ListarFuentesPagoCredito(
        ITransaccionUnidadDeTrabajo tx,
        Guid pagoId,
        CancellationToken ct = default);

    /// <summary>Obtiene el estado actual de una cuota de crédito.</summary>
    Task<CuotaCreditoEstadoDatos?> ObtenerCuotaCredito(
        ITransaccionUnidadDeTrabajo tx,
        Guid cuotaId,
        CancellationToken ct = default);

    /// <summary>Actualiza capital pagado, interés pagado y estado de una cuota de crédito restaurada.</summary>
    Task ActualizarCuotaCredito(
        ITransaccionUnidadDeTrabajo tx,
        Guid cuotaId,
        long capitalPagadoCentavos,
        long interesPagadoCentavos,
        string estado,
        CancellationToken ct = default);

    /// <summary>Restaura el monto pagado de un cargo de mora al revertir un pago de crédito.</summary>
    Task<bool> RestaurarCargoCreditoMora(
        ITransaccionUnidadDeTrabajo tx,
        Guid cargoId,
        long montoRevertirCentavos,
        CancellationToken ct = default);

    /// <summary>Verifica si existe un pago, precancelación o alivio posterior vigente sobre el crédito (LIFO).</summary>
    Task<bool> ExisteOperacionPosteriorVigenteEnCredito(
        ITransaccionUnidadDeTrabajo tx,
        Guid creditoId,
        Guid pagoId,
        Guid transaccionOriginalId,
        CancellationToken ct = default);

    /// <summary>Actualiza el saldo capital, interés devengado, estado, capital vencido, días de mora y estado de cartera del crédito tras revertir un pago.</summary>
    Task ActualizarCreditoTrasReversoPago(
        ITransaccionUnidadDeTrabajo tx,
        Guid creditoId,
        long saldoCapitalCentavos,
        string estado,
        DateOnly? fechaOperativa = null,
        long interesRevertidoCentavos = 0L,
        CancellationToken ct = default);

    /// <summary>Registra la intención financiera y la solicitud pendiente de doble firma para un reverso.</summary>
    Task RegistrarIntencionYSolicitudAprobacion(
        ITransaccionUnidadDeTrabajo tx,
        Guid intencionId,
        string comandoId,
        string operacion,
        string cargaJson,
        string huella,
        Guid solicitudAprobacionId,
        Guid solicitadoPor,
        DateTimeOffset solicitadoEnUtc,
        CancellationToken ct = default);

    /// <summary>Resuelve el cargo al socio pagado por una transacción de cobro de cargo.</summary>
    Task<CargoSocioEstadoDatos?> ResolverCargoSocioParaReverso(
        ITransaccionUnidadDeTrabajo tx,
        Guid? cargoSocioIdOpcional,
        Guid asientoOriginalId,
        Guid? socioId,
        string? documentoSoporte,
        long valorCentavos,
        CancellationToken ct = default);

    /// <summary>Restaura el monto pagado y deja el cargo al socio en estado <c>PENDIENTE</c>.</summary>
    Task RestaurarCargoSocio(
        ITransaccionUnidadDeTrabajo tx,
        Guid cargoSocioId,
        long nuevoPagadoCentavos,
        CancellationToken ct = default);

    /// <summary>Obtiene el desembolso y el crédito para su anulación.</summary>
    Task<DesembolsoParaAnulacionDatos?> ObtenerDesembolsoParaAnulacion(
        ITransaccionUnidadDeTrabajo tx,
        Guid creditoId,
        CancellationToken ct = default);

    /// <summary>Cuenta los pagos vigentes registrados sobre un crédito.</summary>
    Task<int> ContarPagosVigentesCredito(
        ITransaccionUnidadDeTrabajo tx,
        Guid creditoId,
        CancellationToken ct = default);

    /// <summary>Obtiene la suma total de bloqueos vigentes en <c>aho_bloqueo_ahorro</c> para una cuenta.</summary>
    Task<long> ObtenerTotalBloqueadoVigenteCuenta(
        ITransaccionUnidadDeTrabajo tx,
        Guid cuentaAhorroId,
        CancellationToken ct = default);

    /// <summary>Resuelve el contrato y el monto originalmente acreditado en el desembolso.</summary>
    Task<(Guid VersionProductoId, long MontoAcreditadoCentavos)?> ResolverMovimientoDesembolso(
        ITransaccionUnidadDeTrabajo tx,
        Guid transaccionDesembolsoId,
        Guid cuentaAhorroId,
        CancellationToken ct = default);

    /// <summary>Resuelve el contrato en el que se acreditó el desembolso.</summary>
    Task<Guid?> ResolverVersionDeDesembolso(
        ITransaccionUnidadDeTrabajo tx,
        Guid transaccionDesembolsoId,
        Guid cuentaAhorroId,
        long valorNetoCentavos,
        CancellationToken ct = default);

    /// <summary>Lista los bloqueos de ahorro vigentes vinculados al crédito (<c>ENCAJE_CREDITO</c> o <c>GARANTE</c>).</summary>
    Task<IReadOnlyList<BloqueoGarantiaCreditoDatos>> ListarBloqueosGarantiaVigentesPorCredito(
        ITransaccionUnidadDeTrabajo tx,
        Guid creditoId,
        CancellationToken ct = default);

    /// <summary>Libera los bloqueos de ahorro del crédito, recalcula <c>saldo_bloqueado</c> y cierra garantías reales vigentes.</summary>
    Task LiberarGarantiasYBloqueosDeCredito(
        ITransaccionUnidadDeTrabajo tx,
        Guid creditoId,
        IReadOnlyList<BloqueoGarantiaCreditoDatos> bloqueos,
        DateOnly fechaOperativa,
        CancellationToken ct = default);

    /// <summary>Deja el crédito en estado <c>CANCELADO</c> con saldo capital en cero por anulación del desembolso.</summary>
    Task CancelarCreditoPorAnulacionDesembolso(
        ITransaccionUnidadDeTrabajo tx,
        Guid creditoId,
        CancellationToken ct = default);
}
