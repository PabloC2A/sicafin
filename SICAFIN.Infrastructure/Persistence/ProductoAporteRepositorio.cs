using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class ProductoAporteRepositorio : IProductoAporteRepositorio
{
    private readonly SicafinDbContext _context;

    public ProductoAporteRepositorio(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<ProductoAporte?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await _context.ProductosAporte.FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task<ProductoAporte?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default)
    {
        var n = (nombre ?? string.Empty).Trim();
        return await _context.ProductosAporte.FirstOrDefaultAsync(p => p.Nombre == n, ct);
    }

    public async Task<IReadOnlyList<ProductoAporte>> ListarAsync(bool soloActivos = false, CancellationToken ct = default)
    {
        var query = _context.ProductosAporte.AsQueryable();
        if (soloActivos)
            query = query.Where(p => p.Activo);
        return await query.OrderBy(p => p.Nombre).ToListAsync(ct);
    }

    public async Task AgregarAsync(ProductoAporte producto, CancellationToken ct = default) =>
        await _context.ProductosAporte.AddAsync(producto, ct);

    public void Actualizar(ProductoAporte producto) =>
        _context.ProductosAporte.Update(producto);
}
