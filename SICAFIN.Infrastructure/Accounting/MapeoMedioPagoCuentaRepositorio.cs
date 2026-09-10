using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Accounting;

internal sealed class MapeoMedioPagoCuentaRepositorio : IMapeoMedioPagoCuentaRepositorio
{
    private readonly SicafinDbContext _context;

    public MapeoMedioPagoCuentaRepositorio(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<MapeoMedioPagoCuenta?> ObtenerPorMedioAsync(Guid medioPagoId, CancellationToken ct = default)
    {
        return await _context.MapeosMedioPagoCuenta
            .FirstOrDefaultAsync(m => m.MedioPagoId == medioPagoId, ct);
    }

    public async Task AgregarAsync(MapeoMedioPagoCuenta mapeo, CancellationToken ct = default)
    {
        await _context.MapeosMedioPagoCuenta.AddAsync(mapeo, ct);
    }

    public async Task<IReadOnlyList<MapeoMedioPagoCuenta>> ListarAsync(CancellationToken ct = default)
    {
        return await _context.MapeosMedioPagoCuenta.ToListAsync(ct);
    }
}
