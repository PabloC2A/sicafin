using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class ProductoAporteRepositorio : RepositorioBase<ProductoAporte>, IProductoAporteRepositorio
{
    public ProductoAporteRepositorio(SicafinDbContext context) : base(context) { }

    public async Task<ProductoAporte?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task<ProductoAporte?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default)
    {
        var n = (nombre ?? string.Empty).Trim();
        return await Set.FirstOrDefaultAsync(p => p.Nombre == n, ct);
    }

    public async Task<IReadOnlyList<ProductoAporte>> ListarAsync(bool soloActivos = false, CancellationToken ct = default)
    {
        var query = Set.AsNoTracking().AsQueryable();
        if (soloActivos)
            query = query.Where(p => p.Activo);
        return await query.OrderBy(p => p.Nombre).ToListAsync(ct);
    }
}
