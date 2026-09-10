using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Accounting;

internal sealed class MapeoContableRepositorio : IMapeoContableRepositorio
{
    private readonly SicafinDbContext _context;

    public MapeoContableRepositorio(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<MapeoContable?> ObtenerAsync(string operacion, Guid productoId, CancellationToken ct = default)
    {
        operacion = operacion.Trim().ToUpperInvariant();

        return await _context.MapeosContables.FirstOrDefaultAsync(
            m => m.Operacion == operacion && m.ProductoId == productoId, ct)
            ?? await _context.MapeosContables.FirstOrDefaultAsync(
                m => m.Operacion == operacion && m.ProductoId == MapeoContable.Global, ct);
    }

    public async Task AgregarAsync(MapeoContable mapeo, CancellationToken ct = default)
    {
        await _context.MapeosContables.AddAsync(mapeo, ct);
    }

    public async Task<IReadOnlyList<MapeoContable>> ListarAsync(CancellationToken ct = default)
    {
        return await _context.MapeosContables.OrderBy(m => m.Operacion).ToListAsync(ct);
    }
}
