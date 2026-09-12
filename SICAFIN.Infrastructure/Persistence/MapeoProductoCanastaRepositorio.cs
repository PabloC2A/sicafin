using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Catalogos;
namespace SICAFIN.Infrastructure.Persistence;

internal sealed class MapeoProductoCanastaRepositorio(SicafinDbContext context) : RepositorioBase<MapeoProductoCanasta>(context), IMapeoProductoCanastaRepositorio
{

    public async Task<MapeoProductoCanasta?> ObtenerPorProductoAsync(Guid productoCreditoId, CancellationToken ct = default)
    {
        return await Set
            .FirstOrDefaultAsync(m => m.ProductoCreditoId == productoCreditoId, ct);
    }

    public async Task<IReadOnlyList<MapeoProductoCanasta>> ListarAsync(CancellationToken ct = default)
    {
        return await Set.AsNoTracking().ToListAsync(ct);
    }
}
