namespace SICAFIN.Domain.Seguridad;

public interface IRolRepositorio
{
    Task<Rol?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task<Rol?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default);
    Task AgregarAsync(Rol rol, CancellationToken ct = default);
    void Actualizar(Rol rol);
    Task<IReadOnlyList<Rol>> ObtenerTodosAsync(CancellationToken ct = default);
}
