using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.TesoreriaEInversiones;

namespace SICAFIN.Aplicacion.Puertos.TesoreriaEInversiones;

/// <summary>
/// Puerto de persistencia de <see cref="CuentaInstitucional"/>, <see cref="MovimientoBancario"/> y
/// <see cref="ConciliacionBancaria"/> (<c>tes_cuenta_institucional</c>, <c>tes_movimiento_bancario</c>,
/// <c>tes_conciliacion_bancaria</c>; <c>SCRUM-98</c>, <c>ADR-035</c>).
/// </summary>
public interface ICuentaInstitucionalRepositorio
{
    /// <summary>Verifica si la cuenta contable existe en <c>con_plan_cuenta</c> y acepta movimientos.</summary>
    Task<bool> ExisteCuentaContableMovimiento(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cuentaContableId,
        CancellationToken ct = default);

    /// <summary>Obtiene una cuenta institucional por su identificador.</summary>
    Task<CuentaInstitucional?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cuentaInstId,
        CancellationToken ct = default);

    /// <summary>Obtiene una cuenta institucional por entidad financiera y número de cuenta.</summary>
    Task<CuentaInstitucional?> ObtenerPorEntidadYNumero(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid entidadSfnId,
        string numero,
        CancellationToken ct = default);

    /// <summary>Inserta una nueva cuenta institucional.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        CuentaInstitucional cuenta,
        CancellationToken ct = default);

    /// <summary>Verifica si existe una transacción vigente asociada al identificador indicado.</summary>
    Task<bool> ExisteTransaccionVigente(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid transaccionId,
        CancellationToken ct = default);

    /// <summary>Inserta un movimiento bancario del extracto.</summary>
    Task InsertarMovimiento(
        ITransaccionUnidadDeTrabajo transaccion,
        MovimientoBancario movimiento,
        CancellationToken ct = default);

    /// <summary>Lista los movimientos bancarios registrados para la cuenta dentro del rango de fechas.</summary>
    Task<IReadOnlyList<MovimientoBancario>> ListarMovimientosPorPeriodo(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cuentaInstId,
        DateOnly desde,
        DateOnly hasta,
        CancellationToken ct = default);

    /// <summary>Calcula el saldo contable en libros de la cuenta al corte del período.</summary>
    Task<Dinero> ObtenerSaldoLibrosAlCorte(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cuentaContableId,
        DateOnly fechaCorte,
        CancellationToken ct = default);

    /// <summary>Lista los movimientos contables aprobados de la cuenta dentro del período.</summary>
    Task<IReadOnlyList<MovimientoContableCuenta>> ListarMovimientosContablesPeriodo(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cuentaContableId,
        DateOnly desde,
        DateOnly hasta,
        CancellationToken ct = default);

    /// <summary>Inserta la conciliación bancaria mensual del período.</summary>
    Task InsertarConciliacion(
        ITransaccionUnidadDeTrabajo transaccion,
        ConciliacionBancaria conciliacion,
        CancellationToken ct = default);

    /// <summary>Obtiene una conciliación bancaria por su identificador.</summary>
    Task<ConciliacionBancaria?> ObtenerConciliacionPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid conciliacionId,
        CancellationToken ct = default);
}
