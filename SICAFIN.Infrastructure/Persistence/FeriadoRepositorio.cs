using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class FeriadoRepositorio : IFeriadoRepositorio
{
    private readonly SicafinDbContext _context;

    public FeriadoRepositorio(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<Feriado?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await _context.Feriados.FirstOrDefaultAsync(f => f.Id == id, ct);

    public async Task<Feriado?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default)
    {
        var n = (nombre ?? string.Empty).Trim();
        return await _context.Feriados.FirstOrDefaultAsync(f => f.Nombre == n, ct);
    }

    public async Task<IReadOnlyList<Feriado>> ListarAsync(bool soloActivos = false, CancellationToken ct = default)
    {
        var query = _context.Feriados.AsQueryable();
        if (soloActivos)
            query = query.Where(f => f.Activo);
        return await query.OrderBy(f => f.Desde).ToListAsync(ct);
    }

    public async Task<bool> EsFeriadoAsync(DateOnly fecha, CancellationToken ct = default) =>
        await _context.Feriados.AnyAsync(f => f.Activo && f.Desde <= fecha && fecha <= f.Hasta, ct);

    public async Task AgregarAsync(Feriado feriado, CancellationToken ct = default) =>
        await _context.Feriados.AddAsync(feriado, ct);

    public void Actualizar(Feriado feriado) =>
        _context.Feriados.Update(feriado);
}
