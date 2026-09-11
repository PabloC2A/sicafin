using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Creditos;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class PausaMoraRepositorio : RepositorioBase<PausaMora>, IPausaMoraRepositorio
{
    public PausaMoraRepositorio(SicafinDbContext context) : base(context) { }

    public async Task<IReadOnlyList<PausaMora>> ListarVigentesAsync(Guid creditoId, DateOnly fecha, CancellationToken ct = default)
    {
        return await Set.AsNoTracking()
            .Where(p => p.CreditoId == creditoId && p.Desde <= fecha && p.Hasta >= fecha)
            .ToListAsync(ct);
    }
}
