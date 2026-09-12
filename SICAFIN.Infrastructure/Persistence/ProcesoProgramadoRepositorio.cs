using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class ProcesoProgramadoRepositorio(SicafinDbContext context) : RepositorioBase<ProcesoProgramado>(context), IProcesoProgramadoRepositorio
{
    public async Task<ProcesoProgramado?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await Set.Include(p => p.Parametros).FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task<ProcesoProgramado?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default)
    {
        var n = (nombre ?? string.Empty).Trim().ToUpperInvariant();
        return await Set.Include(p => p.Parametros).FirstOrDefaultAsync(p => p.Nombre == n, ct);
    }

    public async Task<IReadOnlyList<ProcesoProgramado>> ListarAsync(bool soloActivos = false, CancellationToken ct = default)
    {
        var query = Set.AsNoTracking().Include(p => p.Parametros).AsQueryable();
        if (soloActivos)
            query = query.Where(p => p.Activo);
        return await query.OrderBy(p => p.Nombre).ToListAsync(ct);
    }
}
