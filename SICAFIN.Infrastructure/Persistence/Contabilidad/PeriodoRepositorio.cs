using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Infrastructure.Persistence.Contabilidad;

internal sealed class PeriodoRepositorio(SicafinDbContext context)
    : RepositorioBase<PeriodoContable>(context), IPeriodoRepositorio
{
    // Local primero: un período abierto en esta misma unidad de trabajo (el paso de mes dentro de un lote) aún no está
    // en la base, y sin esto cada cuenta del lote crearía otro período del mismo mes.
    public async Task<PeriodoContable?> ObtenerAsync(int anio, int mes, CancellationToken ct = default) =>
        Set.Local.FirstOrDefault(p => p.Anio == anio && p.Mes == mes)
        ?? await Set.FirstOrDefaultAsync(p => p.Anio == anio && p.Mes == mes, ct);

    public async Task<PeriodoContable?> ObtenerUltimoAsync(CancellationToken ct = default) =>
        await Set.AsNoTracking()
            .OrderByDescending(p => p.Anio)
            .ThenByDescending(p => p.Mes)
            .FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<PeriodoContable>> ListarAsync(CancellationToken ct = default) =>
        await Set.AsNoTracking()
            .OrderBy(p => p.Anio)
            .ThenBy(p => p.Mes)
            .ToListAsync(ct);
}
