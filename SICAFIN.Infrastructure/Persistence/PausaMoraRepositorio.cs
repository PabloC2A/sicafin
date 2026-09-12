using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Creditos;
namespace SICAFIN.Infrastructure.Persistence;

internal sealed class PausaMoraRepositorio(SicafinDbContext context) : RepositorioBase<PausaMora>(context), IPausaMoraRepositorio
{

    public async Task<IReadOnlyList<PausaMora>> ListarVigentesAsync(Guid creditoId, DateOnly fecha, CancellationToken ct = default)
    {
        return await Set.AsNoTracking()
            .Where(p => p.CreditoId == creditoId && p.Desde <= fecha && p.Hasta >= fecha)
            .ToListAsync(ct);
    }
}
