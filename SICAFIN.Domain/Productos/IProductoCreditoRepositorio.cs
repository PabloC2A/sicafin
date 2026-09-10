namespace SICAFIN.Domain.Productos;

public interface IProductoCreditoRepositorio
{
    Task<ProductoCredito?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task<ProductoCredito?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default);
    Task<IReadOnlyList<ProductoCredito>> ListarAsync(bool soloActivos = false, CancellationToken ct = default);
    Task AgregarAsync(ProductoCredito producto, CancellationToken ct = default);
    void Actualizar(ProductoCredito producto);
}
