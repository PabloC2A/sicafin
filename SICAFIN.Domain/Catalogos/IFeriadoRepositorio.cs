namespace SICAFIN.Domain.Catalogos;

public interface IFeriadoRepositorio
{
    Task<Feriado?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task<Feriado?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default);
    Task<IReadOnlyList<Feriado>> ListarAsync(bool soloActivos = false, CancellationToken ct = default);
    Task<bool> EsFeriadoAsync(DateOnly fecha, CancellationToken ct = default);
    Task AgregarAsync(Feriado feriado, CancellationToken ct = default);
    void Actualizar(Feriado feriado);
}
