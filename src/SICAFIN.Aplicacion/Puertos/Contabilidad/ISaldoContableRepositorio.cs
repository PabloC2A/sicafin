using SICAFIN.Dominio.ContabilidadYNomina;

namespace SICAFIN.Aplicacion.Puertos.Contabilidad;

/// <summary>Puerto de persistencia para saldos contables congelados (<c>con_saldo_contable</c>, <c>SCRUM-57</c>).</summary>
public interface ISaldoContableRepositorio
{
    /// <summary>Calcula los saldos iniciales, débitos, créditos y finales de cada cuenta contable al cierre del periodo.</summary>
    Task<IReadOnlyList<SaldoContable>> CalcularSaldosParaCierre(
        ITransaccionUnidadDeTrabajo transaccion,
        PeriodoContable periodo,
        CancellationToken ct = default);

    /// <summary>Inserta en lote los saldos congelados del periodo en <c>con_saldo_contable</c>.</summary>
    Task InsertarLote(
        ITransaccionUnidadDeTrabajo transaccion,
        IReadOnlyList<SaldoContable> saldos,
        CancellationToken ct = default);

    /// <summary>Lista los saldos congelados ya materializados para un periodo contable.</summary>
    Task<IReadOnlyList<SaldoContable>> ListarPorPeriodo(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid periodoContableId,
        CancellationToken ct = default);
}
