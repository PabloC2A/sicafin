using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class MapeoProductoCanastaRepositorio : RepositorioBase<MapeoProductoCanasta>, IMapeoProductoCanastaRepositorio
{
    public MapeoProductoCanastaRepositorio(SicafinDbContext context) : base(context) { }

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
