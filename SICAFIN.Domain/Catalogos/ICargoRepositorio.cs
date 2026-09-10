namespace SICAFIN.Domain.Catalogos;

public interface ICargoRepositorio
{
    Task<Cargo?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task<Cargo?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default);
    Task<IReadOnlyList<Cargo>> ListarAsync(bool soloActivos = false, CancellationToken ct = default);
    Task AgregarAsync(Cargo cargo, CancellationToken ct = default);
    void Actualizar(Cargo cargo);
}
