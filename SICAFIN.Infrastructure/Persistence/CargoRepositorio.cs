using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class CargoRepositorio : RepositorioBase<Cargo>, ICargoRepositorio
{
    public CargoRepositorio(SicafinDbContext context) : base(context) { }

    public async Task<Cargo?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<Cargo?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default)
    {
        var n = (nombre ?? string.Empty).Trim();
        return await Set.FirstOrDefaultAsync(c => c.Nombre == n, ct);
    }

    public async Task<IReadOnlyList<Cargo>> ListarAsync(bool soloActivos = false, CancellationToken ct = default)
    {
        var query = Set.AsNoTracking().AsQueryable();
        if (soloActivos)
            query = query.Where(c => c.Activo);
        return await query.OrderBy(c => c.Nombre).ToListAsync(ct);
    }
}
