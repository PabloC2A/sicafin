using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Accounting;

internal sealed class CierreContableRepositorio : RepositorioBase<CierreContable>, ICierreContableRepositorio
{
    public CierreContableRepositorio(SicafinDbContext context) : base(context) { }

    public async Task<CierreContable?> UltimoCierreAsync(Guid sucursalId, CancellationToken ct = default)
    {
        return await Set.AsNoTracking()
            .Where(c => c.SucursalId == sucursalId)
            .OrderByDescending(c => c.FechaCierre)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<IReadOnlyList<CierreContable>> ListarAsync(Guid sucursalId, CancellationToken ct = default)
    {
        return await Set.AsNoTracking()
            .Where(c => c.SucursalId == sucursalId)
            .OrderByDescending(c => c.FechaCierre)
            .ToListAsync(ct);
    }
}
