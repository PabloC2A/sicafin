using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Notificaciones;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class SolicitudReestructuraRepositorio : RepositorioBase<SolicitudReestructura>, ISolicitudReestructuraRepositorio
{
    public SolicitudReestructuraRepositorio(SicafinDbContext context) : base(context) { }

    public async Task<SolicitudReestructura?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default)
        => await Set.FirstOrDefaultAsync(s => s.Id == id, ct);

    public async Task<IReadOnlyList<SolicitudReestructura>> ListarPorCreditoAsync(Guid creditoId, CancellationToken ct = default)
        => await Set.AsNoTracking().Where(s => s.CreditoId == creditoId).ToListAsync(ct);
}
