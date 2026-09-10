using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class MonedaRepositorio : IMonedaRepositorio
{
    private readonly SicafinDbContext _context;

    public MonedaRepositorio(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<Moneda?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await _context.Monedas.FirstOrDefaultAsync(m => m.Id == id, ct);

    public async Task<Moneda?> ObtenerPorCodigoAsync(string codigo, CancellationToken ct = default)
    {
        var c = (codigo ?? string.Empty).Trim().ToUpperInvariant();
        return await _context.Monedas.FirstOrDefaultAsync(m => m.Codigo == c, ct);
    }

    public async Task<IReadOnlyList<Moneda>> ListarAsync(bool soloActivas = false, CancellationToken ct = default)
    {
        var query = _context.Monedas.AsQueryable();
        if (soloActivas)
            query = query.Where(m => m.Activa);
        return await query.OrderBy(m => m.Codigo).ToListAsync(ct);
    }

    public async Task AgregarAsync(Moneda moneda, CancellationToken ct = default) =>
        await _context.Monedas.AddAsync(moneda, ct);

    public void Actualizar(Moneda moneda) =>
        _context.Monedas.Update(moneda);
}
