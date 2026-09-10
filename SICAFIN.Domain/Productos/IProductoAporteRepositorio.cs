namespace SICAFIN.Domain.Productos;

public interface IProductoAporteRepositorio
{
    Task<ProductoAporte?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task<ProductoAporte?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default);
    Task<IReadOnlyList<ProductoAporte>> ListarAsync(bool soloActivos = false, CancellationToken ct = default);
    Task AgregarAsync(ProductoAporte producto, CancellationToken ct = default);
    void Actualizar(ProductoAporte producto);
}
