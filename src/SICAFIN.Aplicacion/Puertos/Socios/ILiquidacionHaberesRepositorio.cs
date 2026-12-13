using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.Socios;


namespace SICAFIN.Aplicacion.Puertos.Socios;

/// <summary>
/// Contexto consolidado del socio y su cuenta de ahorro para calcular y pagar la liquidación de haberes
/// (<c>aho_cuenta_ahorro</c>, <c>aho_interes_ahorro_diario</c>, <c>aho_bloqueo_ahorro</c>,
/// <c>cre_credito</c>, <c>per_cargo_socio</c>).
/// </summary>
public sealed record ContextoLiquidacionSocio(
    bool TieneBloqueoJudicialVigente,
    Dinero RetencionGarantiaVigente,
    Dinero DeudaCreditos,
    Dinero DeudaCargosSocio,
    Dinero InteresDevengadoPendiente,
    IReadOnlyList<Guid> DevengosPendientesIds,
    IReadOnlyList<CargoLiquidable> CargosPendientes);

/// <summary>Detalle ordenado para vincular la firma y los abonos a los mismos cargos.</summary>
public sealed record CargoLiquidable(Guid CargoSocioId, long ValorCentavos, long PagadoCentavos);

/// <summary>
/// Puerto de persistencia transaccional del agregado <see cref="LiquidacionHaberes"/> y sus efectos
/// coordinados sobre <c>per_liquidacion_haberes</c>, <c>aho_cuenta_ahorro</c>,
/// <c>aho_capitalizacion_ahorro</c>, <c>aho_interes_ahorro_diario</c> y <c>per_cargo_socio</c>
///
/// </summary>
public interface ILiquidacionHaberesRepositorio
{
    /// <summary>Obtiene una liquidación de haberes por su identificador.</summary>
    Task<LiquidacionHaberes?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid liquidacionId,
        CancellationToken ct = default);

    /// <summary>Obtiene la liquidación de haberes única del socio indicado, o <c>null</c> si aún no existe.</summary>
    Task<LiquidacionHaberes?> ObtenerPorSocioId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        CancellationToken ct = default);

    /// <summary>
    /// Recopila intereses devengados pendientes de capitalizar, bloqueos judiciales/garantías vigentes,
    /// deudas de créditos y cargos pendientes del socio a la fecha operativa.
    /// </summary>
    Task<ContextoLiquidacionSocio> ObtenerContextoLiquidacion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        Guid cuentaAhorroId,
        DateOnly fechaOperativa,
        CancellationToken ct = default);

    /// <summary>Resuelve el identificador de un tipo de transacción en <c>tes_tipo_transaccion</c> por código exacto.</summary>
    Task<Guid?> ObtenerTipoTransaccionIdPorCodigo(
        ITransaccionUnidadDeTrabajo transaccion,
        string codigo,
        CancellationToken ct = default);

    /// <summary>Inserta una nueva liquidación de haberes en <c>per_liquidacion_haberes</c>.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        LiquidacionHaberes liquidacion,
        CancellationToken ct = default);

    /// <summary>Actualiza <c>fecha_pago</c> y <c>transaccion_id</c> de una liquidación pagada o compensada.</summary>
    Task RegistrarPago(
        ITransaccionUnidadDeTrabajo transaccion,
        LiquidacionHaberes liquidacion,
        CancellationToken ct = default);

    /// <summary>
    /// Persiste el movimiento de capitalización de intereses (<c>aho_movimiento_ahorro</c>),
    /// el registro de <c>aho_capitalizacion_ahorro</c>, la marca en <c>aho_interes_ahorro_diario</c>,
    /// el saldo por componente y la cuenta actualizada (<c>interes_acumulado = 0</c>).
    /// </summary>
    Task RegistrarCapitalizacion(
        ITransaccionUnidadDeTrabajo transaccion,
        CuentaAhorro cuenta,
        MovimientoAhorro movimiento,
        Guid capitalizacionId,
        string periodo,
        IReadOnlyList<Guid> devengoIds,
        CancellationToken ct = default);

    /// <summary>
    /// Persiste el débito opcional de liquidación (<c>aho_movimiento_ahorro</c> y <c>aho_saldo_componente</c>)
    /// y actualiza <c>aho_cuenta_ahorro</c> a estado <c>CANCELADA</c> con su fecha y causal de cierre.
    /// </summary>
    Task RegistrarDebitoYCierreCuenta(
        ITransaccionUnidadDeTrabajo transaccion,
        CuentaAhorro cuenta,
        MovimientoAhorro? movimientoDebito,
        CancellationToken ct = default);

    /// <summary>
    /// Aplica el monto compensado sobre los cargos pendientes del socio en <c>per_cargo_socio</c> en orden cronológico.
    /// </summary>
    Task<Resultado> AplicarCompensacionCargosSocio(
        ITransaccionUnidadDeTrabajo transaccion,
        CuentaAhorro cuenta,
        MovimientoAhorro movimiento,
        IReadOnlyList<CargoLiquidable> cargos,
        CancellationToken ct = default);
}
