namespace SICAFIN.Domain.Personal;

public interface IPersonalRepositorio
{
    Task<Personal?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task<Personal?> ObtenerPorCedulaAsync(string cedula, CancellationToken ct = default);
    Task<Personal?> ObtenerPorCelularAsync(string celular, CancellationToken ct = default);
    Task<IReadOnlyList<Personal>> ListarAsync(bool soloActivos = false, bool soloOficiales = false, CancellationToken ct = default);
    Task AgregarAsync(Personal personal, CancellationToken ct = default);
    void Actualizar(Personal personal);
}
