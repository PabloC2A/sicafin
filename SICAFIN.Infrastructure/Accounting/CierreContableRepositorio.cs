using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Accounting;

internal sealed class CierreContableRepositorio : ICierreContableRepositorio
{
    private readonly SicafinDbContext _context;

    public CierreContableRepositorio(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<CierreContable?> UltimoCierreAsync(Guid sucursalId, CancellationToken ct = default)
    {
        return await _context.CierresContables
            .Where(c => c.SucursalId == sucursalId)
            .OrderByDescending(c => c.FechaCierre)
            .FirstOrDefaultAsync(ct);
    }

    public async Task AgregarAsync(CierreContable cierre, CancellationToken ct = default)
    {
        await _context.CierresContables.AddAsync(cierre, ct);
    }

    public async Task<IReadOnlyList<CierreContable>> ListarAsync(Guid sucursalId, CancellationToken ct = default)
    {
        return await _context.CierresContables
            .Where(c => c.SucursalId == sucursalId)
            .OrderByDescending(c => c.FechaCierre)
            .ToListAsync(ct);
    }
}
