using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class MedioPagoRepositorio : RepositorioBase<MedioPago>, IMedioPagoRepositorio
{
    public MedioPagoRepositorio(SicafinDbContext context) : base(context) { }

    public async Task<MedioPago?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(m => m.Id == id, ct);

    public async Task<MedioPago?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default)
    {
        var n = (nombre ?? string.Empty).Trim();
        return await Set.FirstOrDefaultAsync(m => m.Nombre == n, ct);
    }

    public async Task<IReadOnlyList<MedioPago>> ListarAsync(bool soloActivos = false, CancellationToken ct = default)
    {
        var query = Set.AsNoTracking().AsQueryable();
        if (soloActivos)
            query = query.Where(m => m.Activo);
        return await query.OrderBy(m => m.Orden).ThenBy(m => m.Nombre).ToListAsync(ct);
    }
}
