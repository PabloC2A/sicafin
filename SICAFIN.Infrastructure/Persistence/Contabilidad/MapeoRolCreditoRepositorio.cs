using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Infrastructure.Persistence.Contabilidad;

internal sealed class MapeoRolCreditoRepositorio(SicafinDbContext context)
    : RepositorioBase<MapeoRolCredito>(context), IMapeoRolCreditoRepositorio
{
    public async Task<MapeoRolCredito?> ObtenerAsync(
        Guid productoCreditoId, RolContableCredito rol, Guid medioPagoId, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(
            m => m.ProductoCreditoId == productoCreditoId && m.Rol == rol && m.MedioPagoId == medioPagoId, ct);

    public async Task<string?> NombreDelProductoAsync(Guid productoCreditoId, CancellationToken ct = default) =>
        await Contexto.ProductosCredito.AsNoTracking()
            .Where(p => p.Id == productoCreditoId).Select(p => p.Nombre).FirstOrDefaultAsync(ct);

    public async Task<MapeoRolCredito?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(m => m.Id == id, ct);

    public async Task<IReadOnlyList<MapeoRolCredito>> ListarPorProductoAsync(
        Guid productoCreditoId, CancellationToken ct = default) =>
        await Set.AsNoTracking()
            .Where(m => m.ProductoCreditoId == productoCreditoId)
            .OrderBy(m => m.Rol)
            .ThenBy(m => m.MedioPagoId)
            .ToListAsync(ct);
}
