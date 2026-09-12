using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Infrastructure.Persistence.Contabilidad;

internal sealed class PeriodoRepositorio(SicafinDbContext context)
    : RepositorioBase<PeriodoContable>(context), IPeriodoRepositorio
{
    public async Task<PeriodoContable?> ObtenerAsync(int anio, int mes, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(p => p.Anio == anio && p.Mes == mes, ct);

    public async Task<IReadOnlyList<PeriodoContable>> ListarAsync(CancellationToken ct = default) =>
        await Set.AsNoTracking()
            .OrderBy(p => p.Anio)
            .ThenBy(p => p.Mes)
            .ToListAsync(ct);
}
