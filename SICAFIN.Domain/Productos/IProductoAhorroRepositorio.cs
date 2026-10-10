namespace SICAFIN.Domain.Productos;

public interface IProductoAhorroRepositorio
{
    Task<ProductoAhorro?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task<ProductoAhorro?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default);
    Task<IReadOnlyList<ProductoAhorro>> ListarAsync(bool soloActivos = false, CancellationToken ct = default);
    /// <summary>¿Algún producto tiene asociado el cargo? Un cargo en uso no se puede desactivar.</summary>
    Task<bool> ExisteConCargoAsync(Guid cargoId, CancellationToken ct = default);
    Task AgregarAsync(ProductoAhorro producto, CancellationToken ct = default);
    void Actualizar(ProductoAhorro producto);
}
