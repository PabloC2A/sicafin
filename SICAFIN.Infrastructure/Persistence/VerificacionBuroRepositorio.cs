using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Notificaciones;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class VerificacionBuroRepositorio : RepositorioBase<VerificacionBuro>, IVerificacionBuroRepositorio
{
    public VerificacionBuroRepositorio(SicafinDbContext context) : base(context) { }

    public async Task<IReadOnlyList<VerificacionBuro>> ListarPorCreditoAsync(Guid creditoId, CancellationToken ct = default)
        => await Set.AsNoTracking().Where(v => v.CreditoId == creditoId).ToListAsync(ct);
}
