using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class CanastaMoraRepositorio : RepositorioBase<CanastaMora>, ICanastaMoraRepositorio
{
    public CanastaMoraRepositorio(SicafinDbContext context) : base(context) { }

    public async Task<CanastaMora?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<CanastaMora?> ObtenerPorCodigoAsync(string codigo, CancellationToken ct = default)
    {
        var c = (codigo ?? string.Empty).Trim().ToUpperInvariant();
        return await Set.FirstOrDefaultAsync(x => x.Codigo == c, ct);
    }

    public async Task<IReadOnlyList<CanastaMora>> ListarAsync(CancellationToken ct = default) =>
        await Set.AsNoTracking().OrderBy(c => c.Orden).ToListAsync(ct);
}
