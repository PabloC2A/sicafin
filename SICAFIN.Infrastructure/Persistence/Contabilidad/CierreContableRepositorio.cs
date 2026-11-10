using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Infrastructure.Persistence.Contabilidad;

internal sealed class CierreContableRepositorio(SicafinDbContext context)
    : RepositorioBase<CierreContable>(context), ICierreContableRepositorio
{
    public async Task<CierreContable?> UltimoCierreAsync(Guid sucursalId, CancellationToken ct = default) =>
        await Set.AsNoTracking()
            .Where(c => c.SucursalId == sucursalId)
            .OrderByDescending(c => c.FechaCierre)
            .FirstOrDefaultAsync(ct);

    public async Task<CierreContable?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<IReadOnlyList<CierreContable>> ListarAsync(Guid sucursalId, CancellationToken ct = default) =>
        await Set.AsNoTracking()
            .Where(c => c.SucursalId == sucursalId)
            .OrderByDescending(c => c.FechaCierre)
            .ToListAsync(ct);

    public void Eliminar(CierreContable cierre) => Set.Remove(cierre);
}
