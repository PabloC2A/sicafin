using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class FondoRepositorio : IFondoRepositorio
{
    private readonly SicafinDbContext _context;

    public FondoRepositorio(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<Fondo?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await _context.Fondos.FirstOrDefaultAsync(f => f.Id == id, ct);

    public async Task<Fondo?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default)
    {
        var n = (nombre ?? string.Empty).Trim();
        return await _context.Fondos.FirstOrDefaultAsync(f => f.Nombre == n, ct);
    }

    public async Task<IReadOnlyList<Fondo>> ListarAsync(bool soloActivos = false, CancellationToken ct = default)
    {
        var query = _context.Fondos.AsQueryable();
        if (soloActivos)
            query = query.Where(f => f.Activo);
        return await query.OrderBy(f => f.Nombre).ToListAsync(ct);
    }

    public async Task AgregarAsync(Fondo fondo, CancellationToken ct = default) =>
        await _context.Fondos.AddAsync(fondo, ct);

    public void Actualizar(Fondo fondo) =>
        _context.Fondos.Update(fondo);
}
