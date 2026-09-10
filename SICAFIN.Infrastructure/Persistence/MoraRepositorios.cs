using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class CanastaMoraRepositorio : ICanastaMoraRepositorio
{
    private readonly SicafinDbContext _context;

    public CanastaMoraRepositorio(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<CanastaMora?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await _context.CanastasMora.FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<CanastaMora?> ObtenerPorCodigoAsync(string codigo, CancellationToken ct = default)
    {
        var c = (codigo ?? string.Empty).Trim().ToUpperInvariant();
        return await _context.CanastasMora.FirstOrDefaultAsync(x => x.Codigo == c, ct);
    }

    public async Task<IReadOnlyList<CanastaMora>> ListarAsync(CancellationToken ct = default) =>
        await _context.CanastasMora.OrderBy(c => c.Orden).ToListAsync(ct);

    public async Task AgregarAsync(CanastaMora canasta, CancellationToken ct = default) =>
        await _context.CanastasMora.AddAsync(canasta, ct);

    public void Actualizar(CanastaMora canasta) =>
        _context.CanastasMora.Update(canasta);
}

internal sealed class RangoMoraRepositorio : IRangoMoraRepositorio
{
    private readonly SicafinDbContext _context;

    public RangoMoraRepositorio(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<RangoMora?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await _context.RangosMora.FirstOrDefaultAsync(r => r.Id == id, ct);

    public async Task<RangoMora?> ObtenerPorCodigoAsync(string codigo, CancellationToken ct = default)
    {
        var c = (codigo ?? string.Empty).Trim().ToUpperInvariant();
        return await _context.RangosMora.FirstOrDefaultAsync(r => r.Codigo == c, ct);
    }

    public async Task<IReadOnlyList<RangoMora>> ListarAsync(CancellationToken ct = default) =>
        await _context.RangosMora.OrderBy(r => r.DiasDesde).ToListAsync(ct);

    public async Task<IReadOnlyList<RangoMora>> ListarPorCanastaAsync(Guid canastaId, CancellationToken ct = default) =>
        await _context.RangosMora
            .Where(r => r.CanastaId == canastaId)
            .OrderBy(r => r.DiasDesde)
            .ToListAsync(ct);

    public async Task AgregarAsync(RangoMora rango, CancellationToken ct = default) =>
        await _context.RangosMora.AddAsync(rango, ct);

    public void Actualizar(RangoMora rango) =>
        _context.RangosMora.Update(rango);
}
