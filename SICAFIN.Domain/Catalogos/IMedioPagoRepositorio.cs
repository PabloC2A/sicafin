namespace SICAFIN.Domain.Catalogos;

public interface IMedioPagoRepositorio
{
    Task<MedioPago?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task<MedioPago?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default);
    Task<IReadOnlyList<MedioPago>> ListarAsync(bool soloActivos = false, CancellationToken ct = default);
    Task AgregarAsync(MedioPago medioPago, CancellationToken ct = default);
    void Actualizar(MedioPago medioPago);
}
