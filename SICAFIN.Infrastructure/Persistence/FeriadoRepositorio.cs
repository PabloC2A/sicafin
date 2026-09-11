using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class FeriadoRepositorio : RepositorioBase<Feriado>, IFeriadoRepositorio
{
    public FeriadoRepositorio(SicafinDbContext context) : base(context) { }

    public async Task<Feriado?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(f => f.Id == id, ct);

    public async Task<Feriado?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default)
    {
        var n = (nombre ?? string.Empty).Trim();
        return await Set.FirstOrDefaultAsync(f => f.Nombre == n, ct);
    }

    public async Task<IReadOnlyList<Feriado>> ListarAsync(bool soloActivos = false, CancellationToken ct = default)
    {
        var query = Set.AsNoTracking().AsQueryable();
        if (soloActivos)
            query = query.Where(f => f.Activo);
        return await query.OrderBy(f => f.Desde).ToListAsync(ct);
    }

    public async Task<bool> EsFeriadoAsync(DateOnly fecha, CancellationToken ct = default) =>
        await Set.AnyAsync(f => f.Activo && f.Desde <= fecha && fecha <= f.Hasta, ct);
}
