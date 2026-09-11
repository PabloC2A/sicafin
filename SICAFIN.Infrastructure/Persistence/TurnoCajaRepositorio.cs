using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Caja;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class TurnoCajaRepositorio : RepositorioBase<TurnoCaja>, ITurnoCajaRepositorio
{
    public TurnoCajaRepositorio(SicafinDbContext context) : base(context) { }

    public async Task<TurnoCaja?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(t => t.Id == id, ct);

    public async Task<TurnoCaja?> ObtenerAbiertoPorCajaAsync(Guid cajaId, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(
            t => t.CajaId == cajaId && t.Estado == EstadoTurno.Abierto, ct);

    public async Task<IReadOnlyList<TurnoCaja>> ListarAsync(
        Guid? cajaId = null, bool? soloAbiertos = null, CancellationToken ct = default)
    {
        var query = Set.AsNoTracking().AsQueryable();
        if (cajaId.HasValue)
            query = query.Where(t => t.CajaId == cajaId.Value);
        if (soloAbiertos.HasValue)
            query = soloAbiertos.Value
                ? query.Where(t => t.Estado == EstadoTurno.Abierto)
                : query.Where(t => t.Estado == EstadoTurno.Cerrado);
        return await query.OrderByDescending(t => t.AperturaEn).ToListAsync(ct);
    }
}
