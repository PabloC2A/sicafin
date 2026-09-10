namespace SICAFIN.Domain.Seguridad;

public interface IUsuarioRepositorio
{
    Task<Usuario?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task<Usuario?> ObtenerPorCodigoAsync(string codigo, CancellationToken ct = default);
    Task AgregarAsync(Usuario usuario, CancellationToken ct = default);
    void Actualizar(Usuario usuario);
    Task<IReadOnlyList<Usuario>> ObtenerTodosAsync(CancellationToken ct = default);
}
