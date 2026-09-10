using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Caja;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class CajaRepositorio : ICajaRepositorio
{
    private readonly SicafinDbContext _context;

    public CajaRepositorio(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<Domain.Caja.Caja?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await _context.Cajas.FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<Domain.Caja.Caja?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default)
    {
        var n = (nombre ?? string.Empty).Trim();
        return await _context.Cajas.FirstOrDefaultAsync(c => c.Nombre == n, ct);
    }

    public async Task<IReadOnlyList<Domain.Caja.Caja>> ListarAsync(bool soloActivas = false, CancellationToken ct = default)
    {
        var query = _context.Cajas.AsQueryable();
        if (soloActivas)
            query = query.Where(c => c.Activa);
        return await query.OrderBy(c => c.Nombre).ToListAsync(ct);
    }

    public async Task AgregarAsync(Domain.Caja.Caja caja, CancellationToken ct = default) =>
        await _context.Cajas.AddAsync(caja, ct);

    public void Actualizar(Domain.Caja.Caja caja) =>
        _context.Cajas.Update(caja);
}
