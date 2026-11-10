using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Infrastructure.Persistence.Contabilidad;

internal sealed class MapeoActividadFinancieraRepositorio(SicafinDbContext context)
    : RepositorioBase<MapeoActividadFinanciera>(context), IMapeoActividadFinancieraRepositorio
{
    public async Task<MapeoActividadFinanciera?> ObtenerAsync(ActividadFinanciera actividad, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(m => m.Actividad == actividad, ct);

    public async Task<MapeoActividadFinanciera?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(m => m.Id == id, ct);

    public async Task<IReadOnlyList<MapeoActividadFinanciera>> ListarAsync(CancellationToken ct = default) =>
        await Set.AsNoTracking().OrderBy(m => m.Actividad).ToListAsync(ct);

    public void Eliminar(MapeoActividadFinanciera mapeo) => Set.Remove(mapeo);
}
