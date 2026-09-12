using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class EtiquetaMoraRepositorio(SicafinDbContext context) : RepositorioBase<EtiquetaMoraCredito>(context), IEtiquetaMoraRepositorio
{

    public async Task<EtiquetaMoraCredito?> ObtenerPorCreditoAsync(Guid creditoId, CancellationToken ct = default)
    {
        return await Set.FirstOrDefaultAsync(e => e.CreditoId == creditoId, ct);
    }
}
