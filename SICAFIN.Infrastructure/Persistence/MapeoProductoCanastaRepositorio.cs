using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class MapeoProductoCanastaRepositorio : IMapeoProductoCanastaRepositorio
{
    private readonly SicafinDbContext _context;

    public MapeoProductoCanastaRepositorio(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<MapeoProductoCanasta?> ObtenerPorProductoAsync(Guid productoCreditoId, CancellationToken ct = default)
    {
        return await _context.MapeosProductoCanasta
            .FirstOrDefaultAsync(m => m.ProductoCreditoId == productoCreditoId, ct);
    }

    public async Task AgregarAsync(MapeoProductoCanasta mapeo, CancellationToken ct = default)
    {
        await _context.MapeosProductoCanasta.AddAsync(mapeo, ct);
    }

    public async Task<IReadOnlyList<MapeoProductoCanasta>> ListarAsync(CancellationToken ct = default)
    {
        return await _context.MapeosProductoCanasta.ToListAsync(ct);
    }
}
