using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class ServicioExternoRepositorio(SicafinDbContext context) : RepositorioBase<ServicioExterno>(context), IServicioExternoRepositorio
{
    public async Task<ServicioExterno?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await Set.Include(s => s.Propiedades).FirstOrDefaultAsync(s => s.Id == id, ct);

    public async Task<ServicioExterno?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default)
    {
        var n = (nombre ?? string.Empty).Trim();
        return await Set.Include(s => s.Propiedades).FirstOrDefaultAsync(s => s.Nombre == n, ct);
    }

    public async Task<IReadOnlyList<ServicioExterno>> ListarAsync(bool soloHabilitados = false, CancellationToken ct = default)
    {
        var query = Set.AsNoTracking().Include(s => s.Propiedades).AsQueryable();
        if (soloHabilitados)
            query = query.Where(s => s.Habilitado);
        return await query.OrderBy(s => s.Nombre).ToListAsync(ct);
    }
}
