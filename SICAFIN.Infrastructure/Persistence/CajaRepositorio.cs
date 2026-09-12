using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Caja;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class CajaRepositorio : RepositorioBase<Caja>, ICajaRepositorio
{
    public CajaRepositorio(SicafinDbContext context) : base(context) { }

    public async Task<Domain.Caja.Caja?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<Domain.Caja.Caja?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default)
    {
        var n = (nombre ?? string.Empty).Trim();
        return await Set.FirstOrDefaultAsync(c => c.Nombre == n, ct);
    }

    public async Task<IReadOnlyList<Domain.Caja.Caja>> ListarAsync(bool soloActivas = false, CancellationToken ct = default)
    {
        var query = Set.AsNoTracking().AsQueryable();
        if (soloActivas)
            query = query.Where(c => c.Activa);
        return await query.OrderBy(c => c.Nombre).ToListAsync(ct);
    }
}
