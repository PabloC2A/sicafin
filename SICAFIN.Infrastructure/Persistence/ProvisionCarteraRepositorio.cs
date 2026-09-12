using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Creditos;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class ProvisionCarteraRepositorio : RepositorioBase<ProvisionCartera>, IProvisionCarteraRepositorio
{
    public ProvisionCarteraRepositorio(SicafinDbContext context) : base(context) { }

    public async Task<IReadOnlyList<ProvisionCartera>> ListarPeriodoAsync(int anio, int mes, CancellationToken ct = default)
    {
        return await Set.AsNoTracking()
            .Where(p => p.Anio == anio && p.Mes == mes)
            .ToListAsync(ct);
    }
}
