namespace SICAFIN.Domain.Catalogos;

public interface ICanastaMoraRepositorio
{
    Task<CanastaMora?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task<CanastaMora?> ObtenerPorCodigoAsync(string codigo, CancellationToken ct = default);
    Task<IReadOnlyList<CanastaMora>> ListarAsync(CancellationToken ct = default);
    Task AgregarAsync(CanastaMora canasta, CancellationToken ct = default);
    void Actualizar(CanastaMora canasta);
}

public interface IRangoMoraRepositorio
{
    Task<RangoMora?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task<RangoMora?> ObtenerPorCodigoAsync(string codigo, CancellationToken ct = default);
    Task<IReadOnlyList<RangoMora>> ListarAsync(CancellationToken ct = default);
    Task<IReadOnlyList<RangoMora>> ListarPorCanastaAsync(Guid canastaId, CancellationToken ct = default);
    Task AgregarAsync(RangoMora rango, CancellationToken ct = default);
    void Actualizar(RangoMora rango);
}
