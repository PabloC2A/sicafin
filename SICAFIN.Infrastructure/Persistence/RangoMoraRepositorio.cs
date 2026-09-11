using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class RangoMoraRepositorio : RepositorioBase<RangoMora>, IRangoMoraRepositorio
{
    public RangoMoraRepositorio(SicafinDbContext context) : base(context) { }

    public async Task<RangoMora?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(r => r.Id == id, ct);

    public async Task<RangoMora?> ObtenerPorCodigoAsync(string codigo, CancellationToken ct = default)
    {
        var c = (codigo ?? string.Empty).Trim().ToUpperInvariant();
        return await Set.FirstOrDefaultAsync(r => r.Codigo == c, ct);
    }

    public async Task<IReadOnlyList<RangoMora>> ListarAsync(CancellationToken ct = default) =>
        await Set.AsNoTracking().OrderBy(r => r.DiasDesde).ToListAsync(ct);

    public async Task<IReadOnlyList<RangoMora>> ListarPorCanastaAsync(Guid canastaId, CancellationToken ct = default) =>
        await Set.AsNoTracking()
            .Where(r => r.CanastaId == canastaId)
            .OrderBy(r => r.DiasDesde)
            .ToListAsync(ct);
}
