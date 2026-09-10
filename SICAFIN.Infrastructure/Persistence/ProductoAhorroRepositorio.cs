using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class ProductoAhorroRepositorio : IProductoAhorroRepositorio
{
    private readonly SicafinDbContext _context;

    public ProductoAhorroRepositorio(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<ProductoAhorro?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await _context.ProductosAhorro.FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task<ProductoAhorro?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default)
    {
        var n = (nombre ?? string.Empty).Trim();
        return await _context.ProductosAhorro.FirstOrDefaultAsync(p => p.Nombre == n, ct);
    }

    public async Task<IReadOnlyList<ProductoAhorro>> ListarAsync(bool soloActivos = false, CancellationToken ct = default)
    {
        var query = _context.ProductosAhorro.AsQueryable();
        if (soloActivos)
            query = query.Where(p => p.Activo);
        return await query.OrderBy(p => p.Nombre).ToListAsync(ct);
    }

    public async Task AgregarAsync(ProductoAhorro producto, CancellationToken ct = default) =>
        await _context.ProductosAhorro.AddAsync(producto, ct);

    public void Actualizar(ProductoAhorro producto) =>
        _context.ProductosAhorro.Update(producto);
}
