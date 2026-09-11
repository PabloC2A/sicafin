using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Creditos;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class EtiquetaMoraRepositorio : RepositorioBase<EtiquetaMoraCredito>, IEtiquetaMoraRepositorio
{
    public EtiquetaMoraRepositorio(SicafinDbContext context) : base(context) { }

    public async Task<EtiquetaMoraCredito?> ObtenerPorCreditoAsync(Guid creditoId, CancellationToken ct = default)
    {
        return await Set.FirstOrDefaultAsync(e => e.CreditoId == creditoId, ct);
    }
}
