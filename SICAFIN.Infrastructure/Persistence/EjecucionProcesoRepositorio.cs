using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class EjecucionProcesoRepositorio(SicafinDbContext context) : RepositorioBase<EjecucionProceso>(context), IEjecucionProcesoRepositorio
{

    public async Task<EjecucionProceso?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(e => e.Id == id, ct);

    public async Task<IReadOnlyList<EjecucionProceso>> ListarPorProcesoAsync(Guid procesoId, int tope = 50, CancellationToken ct = default) =>
        await Set.AsNoTracking()
            .Where(e => e.ProcesoId == procesoId)
            .OrderByDescending(e => e.Inicio)
            .Take(tope)
            .ToListAsync(ct);
}
