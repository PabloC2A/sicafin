using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Accounting;

internal sealed class MapeoMedioPagoCuentaRepositorio : RepositorioBase<MapeoMedioPagoCuenta>, IMapeoMedioPagoCuentaRepositorio
{
    public MapeoMedioPagoCuentaRepositorio(SicafinDbContext context) : base(context) { }

    public async Task<MapeoMedioPagoCuenta?> ObtenerPorMedioAsync(Guid medioPagoId, CancellationToken ct = default)
    {
        return await Set
            .FirstOrDefaultAsync(m => m.MedioPagoId == medioPagoId, ct);
    }

    public async Task<IReadOnlyList<MapeoMedioPagoCuenta>> ListarAsync(CancellationToken ct = default)
    {
        return await Set.AsNoTracking().ToListAsync(ct);
    }
}
