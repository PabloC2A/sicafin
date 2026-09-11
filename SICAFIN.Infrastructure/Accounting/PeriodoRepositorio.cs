using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Accounting;

internal sealed class PeriodoRepositorio : RepositorioBase<PeriodoContable>, IPeriodoRepositorio
{
    public PeriodoRepositorio(SicafinDbContext context) : base(context) { }

    public async Task<PeriodoContable?> ObtenerAsync(int anio, int mes, CancellationToken ct = default)
    {
        return await Set
            .FirstOrDefaultAsync(p => p.Anio == anio && p.Mes == mes, ct);
    }

    public async Task<IReadOnlyList<PeriodoContable>> ListarAsync(CancellationToken ct = default)
    {
        return await Set.AsNoTracking()
            .OrderBy(p => p.Anio)
            .ThenBy(p => p.Mes)
            .ToListAsync(ct);
    }
}
