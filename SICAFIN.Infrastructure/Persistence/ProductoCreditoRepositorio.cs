using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class ProductoCreditoRepositorio : RepositorioBase<ProductoCredito>, IProductoCreditoRepositorio
{
    public ProductoCreditoRepositorio(SicafinDbContext context) : base(context) { }

    public async Task<ProductoCredito?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task<ProductoCredito?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default)
    {
        var n = (nombre ?? string.Empty).Trim();
        return await Set.FirstOrDefaultAsync(p => p.Nombre == n, ct);
    }

    public async Task<IReadOnlyList<ProductoCredito>> ListarAsync(bool soloActivos = false, CancellationToken ct = default)
    {
        var query = Set.AsNoTracking().AsQueryable();
        if (soloActivos)
            query = query.Where(p => p.Activo);
        return await query.OrderBy(p => p.Nombre).ToListAsync(ct);
    }
}
