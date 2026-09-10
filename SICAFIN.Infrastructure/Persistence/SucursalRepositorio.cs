using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class SucursalRepositorio : ISucursalRepositorio
{
    private readonly SicafinDbContext _context;

    public SucursalRepositorio(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<Sucursal?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default)
    {
        return await _context.Sucursales.FirstOrDefaultAsync(s => s.Id == id, ct);
    }

    public async Task<Sucursal?> ObtenerPorCodigoAsync(string codigo, CancellationToken ct = default)
    {
        return await _context.Sucursales.FirstOrDefaultAsync(s => s.Codigo == codigo, ct);
    }

    public async Task AgregarAsync(Sucursal sucursal, CancellationToken ct = default)
    {
        await _context.Sucursales.AddAsync(sucursal, ct);
    }

    public void Actualizar(Sucursal sucursal)
    {
        _context.Sucursales.Update(sucursal);
    }

    public async Task<IReadOnlyList<Sucursal>> ObtenerTodasAsync(CancellationToken ct = default)
    {
        return await _context.Sucursales.OrderBy(s => s.Nombre).ToListAsync(ct);
    }
}
