namespace SICAFIN.Domain.Productos;

public interface IProductoAhorroRepositorio
{
    Task<ProductoAhorro?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task<ProductoAhorro?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default);
    Task<IReadOnlyList<ProductoAhorro>> ListarAsync(bool soloActivos = false, CancellationToken ct = default);
    Task AgregarAsync(ProductoAhorro producto, CancellationToken ct = default);
    void Actualizar(ProductoAhorro producto);
}
