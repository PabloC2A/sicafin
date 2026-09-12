using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class MonedaRepositorio : RepositorioBase<Moneda>, IMonedaRepositorio
{
    public MonedaRepositorio(SicafinDbContext context) : base(context) { }

    public async Task<Moneda?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(m => m.Id == id, ct);

    public async Task<Moneda?> ObtenerPorCodigoAsync(string codigo, CancellationToken ct = default)
    {
        var c = (codigo ?? string.Empty).Trim().ToUpperInvariant();
        return await Set.FirstOrDefaultAsync(m => m.Codigo == c, ct);
    }

    public async Task<IReadOnlyList<Moneda>> ListarAsync(bool soloActivas = false, CancellationToken ct = default)
    {
        var query = Set.AsNoTracking().AsQueryable();
        if (soloActivas)
            query = query.Where(m => m.Activa);
        return await query.OrderBy(m => m.Codigo).ToListAsync(ct);
    }
}
