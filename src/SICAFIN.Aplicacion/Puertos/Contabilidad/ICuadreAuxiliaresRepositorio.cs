using SICAFIN.Dominio.ContabilidadYNomina;

namespace SICAFIN.Aplicacion.Puertos.Contabilidad;

/// <summary>Periodo contable resuelto para la fecha de corte solicitada.</summary>
public sealed record PeriodoCorteContable(
    Guid PeriodoContableId,
    int Anio,
    int Mes,
    string Estado);

/// <summary>
/// Puerto de solo lectura para conciliar auxiliares operativos contra el mayor contable (<c>SCRUM-55</c>).
/// </summary>
public interface ICuadreAuxiliaresRepositorio
{
    /// <summary>Obtiene el periodo contable por identificador explícito.</summary>
    Task<PeriodoCorteContable?> ObtenerPeriodoPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid periodoContableId,
        CancellationToken ct = default);

    /// <summary>Obtiene el periodo contable correspondiente al año y mes de <paramref name="fechaCorte"/>.</summary>
    Task<PeriodoCorteContable?> ObtenerPeriodoPorFecha(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly fechaCorte,
        CancellationToken ct = default);

    /// <summary>Lista transacciones hasta <paramref name="fechaCorte"/> sin asiento contable aprobado equivalente.</summary>
    Task<IReadOnlyList<TransaccionSinAsiento>> ListarTransaccionesSinAsiento(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly fechaCorte,
        CancellationToken ct = default);

    /// <summary>Lista discrepancias internas de saldos de ahorro reportadas por <c>v_aho_conciliacion_saldos</c>.</summary>
    Task<IReadOnlyList<DiscrepanciaSaldoAhorro>> ListarDiscrepanciasAhorro(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);

    /// <summary>
    /// Consulta el saldo de cada auxiliar (ahorros, cartera, caja, inversiones, activos fijos,
    /// depreciación acumulada y financiamientos) junto con su saldo en el mayor contable al corte.
    /// </summary>
    Task<IReadOnlyList<PartidaAuxiliarContable>> ConsultarPartidasAuxiliaresContraMayor(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly fechaCorte,
        Guid? periodoContableId,
        CancellationToken ct = default);
}
