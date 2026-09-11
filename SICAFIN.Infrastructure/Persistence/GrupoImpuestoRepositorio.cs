using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class GrupoImpuestoRepositorio : RepositorioBase<GrupoImpuesto>, IGrupoImpuestoRepositorio
{
    public GrupoImpuestoRepositorio(SicafinDbContext context) : base(context) { }

    public async Task<GrupoImpuesto?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(g => g.Id == id, ct);

    public async Task<GrupoImpuesto?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default)
    {
        var n = (nombre ?? string.Empty).Trim();
        return await Set.FirstOrDefaultAsync(g => g.Nombre == n, ct);
    }

    public async Task<IReadOnlyList<GrupoImpuesto>> ListarAsync(bool soloActivos = false, CancellationToken ct = default)
    {
        var query = Set.AsNoTracking().AsQueryable();
        if (soloActivos)
            query = query.Where(g => g.Activo);
        return await query.OrderBy(g => g.Nombre).ToListAsync(ct);
    }
}
