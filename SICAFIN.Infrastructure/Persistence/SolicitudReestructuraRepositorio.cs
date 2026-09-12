using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Creditos;
namespace SICAFIN.Infrastructure.Persistence;

internal sealed class SolicitudReestructuraRepositorio(SicafinDbContext context) : RepositorioBase<SolicitudReestructura>(context), ISolicitudReestructuraRepositorio
{

    public async Task<SolicitudReestructura?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default)
        => await Set.FirstOrDefaultAsync(s => s.Id == id, ct);

    public async Task<IReadOnlyList<SolicitudReestructura>> ListarPorCreditoAsync(Guid creditoId, CancellationToken ct = default)
        => await Set.AsNoTracking().Where(s => s.CreditoId == creditoId).ToListAsync(ct);
}
