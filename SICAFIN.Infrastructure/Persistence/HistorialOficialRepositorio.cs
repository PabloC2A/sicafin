using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Creditos;
namespace SICAFIN.Infrastructure.Persistence;

internal sealed class HistorialOficialRepositorio(SicafinDbContext context) : RepositorioBase<HistorialOficialCredito>(context), IHistorialOficialRepositorio
{

    public async Task<IReadOnlyList<HistorialOficialCredito>> ListarPorCreditoAsync(Guid creditoId, CancellationToken ct = default)
        => await Set.AsNoTracking().Where(h => h.CreditoId == creditoId).ToListAsync(ct);
}
