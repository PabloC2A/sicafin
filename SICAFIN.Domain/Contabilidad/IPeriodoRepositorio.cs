namespace SICAFIN.Domain.Contabilidad;

public interface IPeriodoRepositorio
{
    Task<PeriodoContable?> ObtenerAsync(int anio, int mes, CancellationToken ct = default);

    /// <summary>Período más reciente (por año y mes), abierto o cerrado; nulo si aún no hay ninguno.</summary>
    Task<PeriodoContable?> ObtenerUltimoAsync(CancellationToken ct = default);

    Task AgregarAsync(PeriodoContable periodo, CancellationToken ct = default);
    void Actualizar(PeriodoContable periodo);
    Task<IReadOnlyList<PeriodoContable>> ListarAsync(CancellationToken ct = default);
}
