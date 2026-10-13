namespace SICAFIN.Domain.Contabilidad;

public interface IMapeoRolProductoRepositorio
{
    /// <summary>Mapeo del rol para el producto y el canal (use <see cref="MapeoRolProducto.CanalPorDefecto"/> sin canal).</summary>
    Task<MapeoRolProducto?> ObtenerAsync(Guid productoId, RolContableAhorro rol, Guid medioPagoId, CancellationToken ct = default);

    Task<MapeoRolProducto?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<MapeoRolProducto>> ListarPorProductoAsync(Guid productoId, CancellationToken ct = default);

    /// <summary>Nombre del producto de ahorro, para que un rol faltante diga a qué producto le falta.</summary>
    Task<string?> NombreDelProductoAsync(Guid productoId, CancellationToken ct = default);

    Task AgregarAsync(MapeoRolProducto mapeo, CancellationToken ct = default);

    void Actualizar(MapeoRolProducto mapeo);
}
