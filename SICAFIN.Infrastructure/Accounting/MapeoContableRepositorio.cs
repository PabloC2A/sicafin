using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Accounting;

internal sealed class MapeoContableRepositorio : RepositorioBase<MapeoContable>, IMapeoContableRepositorio
{
    public MapeoContableRepositorio(SicafinDbContext context) : base(context) { }

    public async Task<MapeoContable?> ObtenerAsync(string operacion, Guid productoId, CancellationToken ct = default)
    {
        operacion = operacion.Trim().ToUpperInvariant();

        return await Set.FirstOrDefaultAsync(
            m => m.Operacion == operacion && m.ProductoId == productoId, ct)
            ?? await Set.FirstOrDefaultAsync(
                m => m.Operacion == operacion && m.ProductoId == MapeoContable.Global, ct);
    }

    public async Task<IReadOnlyList<MapeoContable>> ListarAsync(CancellationToken ct = default)
    {
        return await Set.AsNoTracking().OrderBy(m => m.Operacion).ToListAsync(ct);
    }
}
