using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class GrupoImpuestoRepositorio(SicafinDbContext context) : RepositorioBase<GrupoImpuesto>(context), IGrupoImpuestoRepositorio
{
    public async Task<GrupoImpuesto?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await Set.Include(g => g.Tramos).FirstOrDefaultAsync(g => g.Id == id, ct);

    public async Task<GrupoImpuesto?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default)
    {
        var n = (nombre ?? string.Empty).Trim();
        return await Set.Include(g => g.Tramos).FirstOrDefaultAsync(g => g.Nombre == n, ct);
    }

    public async Task<IReadOnlyList<GrupoImpuesto>> ListarAsync(bool soloActivos = false, CancellationToken ct = default)
    {
        var query = Set.AsNoTracking().Include(g => g.Tramos).AsQueryable();
        if (soloActivos)
            query = query.Where(g => g.Activo);
        return await query.OrderBy(g => g.Nombre).ToListAsync(ct);
    }
}
