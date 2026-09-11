using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Infrastructure.Persistence.Contabilidad;

internal sealed class MapeoContableRepositorio(SicafinDbContext context)
    : RepositorioBase<MapeoContable>(context), IMapeoContableRepositorio
{
    public async Task<MapeoContable?> ObtenerAsync(string operacion, Guid productoId, CancellationToken ct = default)
    {
        operacion = operacion.Trim().ToUpperInvariant();

        return await Set.FirstOrDefaultAsync(
            m => m.Operacion == operacion && m.ProductoId == productoId, ct)
            ?? await Set.FirstOrDefaultAsync(
                m => m.Operacion == operacion && m.ProductoId == MapeoContable.Global, ct);
    }

    public async Task<IReadOnlyList<MapeoContable>> ListarAsync(CancellationToken ct = default) =>
        await Set.AsNoTracking().OrderBy(m => m.Operacion).ToListAsync(ct);
}
