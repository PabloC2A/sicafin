namespace SICAFIN.Domain.Caja;

public interface ICajaRepositorio
{
    Task<Caja?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task<Caja?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default);
    Task<IReadOnlyList<Caja>> ListarAsync(bool soloActivas = false, CancellationToken ct = default);
    Task AgregarAsync(Caja caja, CancellationToken ct = default);
    void Actualizar(Caja caja);
}
