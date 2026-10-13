using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Infrastructure.Persistence.Contabilidad;

internal sealed class MapeoRolProductoRepositorio(SicafinDbContext context)
    : RepositorioBase<MapeoRolProducto>(context), IMapeoRolProductoRepositorio
{
    public async Task<MapeoRolProducto?> ObtenerAsync(Guid productoId, RolContableAhorro rol, Guid medioPagoId, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(
            m => m.ProductoId == productoId && m.Rol == rol && m.MedioPagoId == medioPagoId, ct);

    public async Task<string?> NombreDelProductoAsync(Guid productoId, CancellationToken ct = default) =>
        await Contexto.ProductosAhorro.AsNoTracking()
            .Where(p => p.Id == productoId).Select(p => p.Nombre).FirstOrDefaultAsync(ct);

    public async Task<MapeoRolProducto?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(m => m.Id == id, ct);

    public async Task<IReadOnlyList<MapeoRolProducto>> ListarPorProductoAsync(Guid productoId, CancellationToken ct = default) =>
        await Set.AsNoTracking()
            .Where(m => m.ProductoId == productoId)
            .OrderBy(m => m.Rol)
            .ThenBy(m => m.MedioPagoId)
            .ToListAsync(ct);
}
