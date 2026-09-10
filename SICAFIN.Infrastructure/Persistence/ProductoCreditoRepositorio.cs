using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class ProductoCreditoRepositorio : IProductoCreditoRepositorio
{
    private readonly SicafinDbContext _context;

    public ProductoCreditoRepositorio(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<ProductoCredito?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await _context.ProductosCredito.FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task<ProductoCredito?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default)
    {
        var n = (nombre ?? string.Empty).Trim();
        return await _context.ProductosCredito.FirstOrDefaultAsync(p => p.Nombre == n, ct);
    }

    public async Task<IReadOnlyList<ProductoCredito>> ListarAsync(bool soloActivos = false, CancellationToken ct = default)
    {
        var query = _context.ProductosCredito.AsQueryable();
        if (soloActivos)
            query = query.Where(p => p.Activo);
        return await query.OrderBy(p => p.Nombre).ToListAsync(ct);
    }

    public async Task AgregarAsync(ProductoCredito producto, CancellationToken ct = default) =>
        await _context.ProductosCredito.AddAsync(producto, ct);

    public void Actualizar(ProductoCredito producto) =>
        _context.ProductosCredito.Update(producto);
}
