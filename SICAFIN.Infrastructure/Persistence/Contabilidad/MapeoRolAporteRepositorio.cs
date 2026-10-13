using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Infrastructure.Persistence.Contabilidad;

internal sealed class MapeoRolAporteRepositorio(SicafinDbContext context)
    : RepositorioBase<MapeoRolAporte>(context), IMapeoRolAporteRepositorio
{
    public async Task<MapeoRolAporte?> ObtenerAsync(
        Guid productoAporteId, RolContableAporte rol, Guid medioPagoId, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(
            m => m.ProductoAporteId == productoAporteId && m.Rol == rol && m.MedioPagoId == medioPagoId, ct);

    public async Task<string?> NombreDelProductoAsync(Guid productoAporteId, CancellationToken ct = default) =>
        await Contexto.ProductosAporte.AsNoTracking()
            .Where(p => p.Id == productoAporteId).Select(p => p.Nombre).FirstOrDefaultAsync(ct);

    public async Task<MapeoRolAporte?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(m => m.Id == id, ct);

    public async Task<IReadOnlyList<MapeoRolAporte>> ListarPorProductoAsync(
        Guid productoAporteId, CancellationToken ct = default) =>
        await Set.AsNoTracking()
            .Where(m => m.ProductoAporteId == productoAporteId)
            .OrderBy(m => m.Rol)
            .ThenBy(m => m.MedioPagoId)
            .ToListAsync(ct);
}
