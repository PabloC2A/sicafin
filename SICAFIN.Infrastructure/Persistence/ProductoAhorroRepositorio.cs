using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class ProductoAhorroRepositorio(SicafinDbContext context) : RepositorioBase<ProductoAhorro>(context), IProductoAhorroRepositorio
{

    public async Task<ProductoAhorro?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task<ProductoAhorro?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default)
    {
        var n = (nombre ?? string.Empty).Trim();
        return await Set.FirstOrDefaultAsync(p => p.Nombre == n, ct);
    }

    public async Task<ProductoAhorro?> ObtenerPorNombreCortoAsync(string nombreCorto, CancellationToken ct = default)
    {
        var corto = (nombreCorto ?? string.Empty).Trim().ToUpperInvariant();
        return await Set.FirstOrDefaultAsync(p => p.NombreCorto == corto, ct);
    }

    public async Task<bool> ExisteConCargoAsync(Guid cargoId, CancellationToken ct = default) =>
        await Set.AnyAsync(p => p.Cargos.Any(c => c.CargoId == cargoId), ct);

    public async Task<IReadOnlyList<ProductoAhorro>> ListarAsync(bool soloActivos = false, CancellationToken ct = default)
    {
        var query = Set.AsNoTracking().AsQueryable();
        if (soloActivos)
            query = query.Where(p => p.Activo);
        return await query.OrderBy(p => p.Nombre).ToListAsync(ct);
    }
}
