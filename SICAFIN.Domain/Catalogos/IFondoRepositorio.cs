namespace SICAFIN.Domain.Catalogos;

public interface IFondoRepositorio
{
    Task<Fondo?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task<Fondo?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default);
    Task<IReadOnlyList<Fondo>> ListarAsync(bool soloActivos = false, CancellationToken ct = default);
    Task AgregarAsync(Fondo fondo, CancellationToken ct = default);
    void Actualizar(Fondo fondo);
}
