namespace SICAFIN.Domain.Contabilidad;

public interface IMapeoRolCreditoRepositorio
{
    /// <summary>Mapeo del rol para el producto y el canal (use <see cref="MapeoRolCredito.CanalPorDefecto"/> sin canal).</summary>
    Task<MapeoRolCredito?> ObtenerAsync(
        Guid productoCreditoId, RolContableCredito rol, Guid medioPagoId, CancellationToken ct = default);

    Task<MapeoRolCredito?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<MapeoRolCredito>> ListarPorProductoAsync(Guid productoCreditoId, CancellationToken ct = default);

    /// <summary>Nombre del producto de crédito, para que un rol faltante diga a qué producto le falta.</summary>
    Task<string?> NombreDelProductoAsync(Guid productoCreditoId, CancellationToken ct = default);

    Task AgregarAsync(MapeoRolCredito mapeo, CancellationToken ct = default);

    void Actualizar(MapeoRolCredito mapeo);
}
