using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Creditos;
namespace SICAFIN.Infrastructure.Persistence;

internal sealed class VerificacionBuroRepositorio(SicafinDbContext context) : RepositorioBase<VerificacionBuro>(context), IVerificacionBuroRepositorio
{

    public async Task<IReadOnlyList<VerificacionBuro>> ListarPorCreditoAsync(Guid creditoId, CancellationToken ct = default)
        => await Set.AsNoTracking().Where(v => v.CreditoId == creditoId).ToListAsync(ct);
}
