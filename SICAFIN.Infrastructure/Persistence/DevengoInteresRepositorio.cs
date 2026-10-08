using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Creditos;
namespace SICAFIN.Infrastructure.Persistence;

internal sealed class DevengoInteresRepositorio(SicafinDbContext context)
    : RepositorioBase<DevengoInteresMensual>(context), IDevengoInteresRepositorio
{
    public async Task<DevengoInteresMensual?> ObtenerAsync(Guid creditoId, int anio, int mes, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(d => d.CreditoId == creditoId && d.Anio == anio && d.Mes == mes, ct);

    public async Task<IReadOnlyList<DevengoInteresMensual>> ListarPeriodoAsync(int anio, int mes, CancellationToken ct = default) =>
        await Set.AsNoTracking().Where(d => d.Anio == anio && d.Mes == mes).ToListAsync(ct);
}
