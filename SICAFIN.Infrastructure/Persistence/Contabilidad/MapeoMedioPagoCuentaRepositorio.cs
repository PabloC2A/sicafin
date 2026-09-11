using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Infrastructure.Persistence.Contabilidad;

internal sealed class MapeoMedioPagoCuentaRepositorio(SicafinDbContext context)
    : RepositorioBase<MapeoMedioPagoCuenta>(context), IMapeoMedioPagoCuentaRepositorio
{
    public async Task<MapeoMedioPagoCuenta?> ObtenerPorMedioAsync(Guid medioPagoId, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(m => m.MedioPagoId == medioPagoId, ct);

    public async Task<IReadOnlyList<MapeoMedioPagoCuenta>> ListarAsync(CancellationToken ct = default) =>
        await Set.AsNoTracking().ToListAsync(ct);
}
