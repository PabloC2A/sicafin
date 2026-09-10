namespace SICAFIN.Domain.Clientes;

public interface ISucursalRepositorio
{
    Task<Sucursal?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task<Sucursal?> ObtenerPorCodigoAsync(string codigo, CancellationToken ct = default);
    Task AgregarAsync(Sucursal sucursal, CancellationToken ct = default);
    void Actualizar(Sucursal sucursal);
    Task<IReadOnlyList<Sucursal>> ObtenerTodasAsync(CancellationToken ct = default);
}
