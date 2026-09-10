namespace SICAFIN.Domain.Contabilidad;

public interface IPeriodoRepositorio
{
    Task<PeriodoContable?> ObtenerAsync(int anio, int mes, CancellationToken ct = default);
    Task AgregarAsync(PeriodoContable periodo, CancellationToken ct = default);
    void Actualizar(PeriodoContable periodo);
    Task<IReadOnlyList<PeriodoContable>> ListarAsync(CancellationToken ct = default);
}
