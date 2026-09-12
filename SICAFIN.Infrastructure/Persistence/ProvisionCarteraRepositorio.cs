using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Creditos;
namespace SICAFIN.Infrastructure.Persistence;

internal sealed class ProvisionCarteraRepositorio(SicafinDbContext context) : RepositorioBase<ProvisionCartera>(context), IProvisionCarteraRepositorio
{

    public async Task<IReadOnlyList<ProvisionCartera>> ListarPeriodoAsync(int anio, int mes, CancellationToken ct = default)
    {
        return await Set.AsNoTracking()
            .Where(p => p.Anio == anio && p.Mes == mes)
            .ToListAsync(ct);
    }
}
