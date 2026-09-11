using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Notificaciones;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class HistorialOficialRepositorio : RepositorioBase<HistorialOficialCredito>, IHistorialOficialRepositorio
{
    public HistorialOficialRepositorio(SicafinDbContext context) : base(context) { }

    public async Task<IReadOnlyList<HistorialOficialCredito>> ListarPorCreditoAsync(Guid creditoId, CancellationToken ct = default)
        => await Set.AsNoTracking().Where(h => h.CreditoId == creditoId).ToListAsync(ct);
}
