namespace SICAFIN.Domain.Contabilidad;

public interface IMapeoRolAporteRepositorio
{
    /// <summary>Mapeo del rol para el producto y el canal (use <see cref="MapeoRolAporte.CanalPorDefecto"/> sin canal).</summary>
    Task<MapeoRolAporte?> ObtenerAsync(
        Guid productoAporteId, RolContableAporte rol, Guid medioPagoId, CancellationToken ct = default);

    Task<MapeoRolAporte?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<MapeoRolAporte>> ListarPorProductoAsync(Guid productoAporteId, CancellationToken ct = default);

    /// <summary>Nombre del producto de aporte, para que un rol faltante diga a qué producto le falta.</summary>
    Task<string?> NombreDelProductoAsync(Guid productoAporteId, CancellationToken ct = default);

    Task AgregarAsync(MapeoRolAporte mapeo, CancellationToken ct = default);

    void Actualizar(MapeoRolAporte mapeo);
}
