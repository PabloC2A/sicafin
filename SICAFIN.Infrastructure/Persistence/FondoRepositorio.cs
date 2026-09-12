using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class FondoRepositorio : RepositorioBase<Fondo>, IFondoRepositorio
{
    public FondoRepositorio(SicafinDbContext context) : base(context) { }

    public async Task<Fondo?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(f => f.Id == id, ct);

    public async Task<Fondo?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default)
    {
        var n = (nombre ?? string.Empty).Trim();
        return await Set.FirstOrDefaultAsync(f => f.Nombre == n, ct);
    }

    public async Task<IReadOnlyList<Fondo>> ListarAsync(bool soloActivos = false, CancellationToken ct = default)
    {
        var query = Set.AsNoTracking().AsQueryable();
        if (soloActivos)
            query = query.Where(f => f.Activo);
        return await query.OrderBy(f => f.Nombre).ToListAsync(ct);
    }
}
