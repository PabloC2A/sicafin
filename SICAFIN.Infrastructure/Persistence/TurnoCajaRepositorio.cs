using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Caja;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class TurnoCajaRepositorio(SicafinDbContext context) : RepositorioBase<TurnoCaja>(context), ITurnoCajaRepositorio
{
    public async Task<TurnoCaja?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await Set.Include(t => t.Movimientos).FirstOrDefaultAsync(t => t.Id == id, ct);

    public async Task<TurnoCaja?> ObtenerAbiertoPorCajaAsync(Guid cajaId, CancellationToken ct = default) =>
        await Set.Include(t => t.Movimientos).FirstOrDefaultAsync(
            t => t.CajaId == cajaId && t.Estado == EstadoTurno.Abierto, ct);

    public Task<bool> TieneTurnoAbiertoAsync(string operador, CancellationToken ct = default) =>
        Set.AnyAsync(t => t.Estado == EstadoTurno.Abierto &&
            EF.Functions.Collate(t.OperadorUsuario, "NOCASE") == operador, ct);

    public async Task<IReadOnlyList<TurnoCaja>> ListarAsync(
        Guid? cajaId = null, bool? soloAbiertos = null, CancellationToken ct = default)
    {
        var query = Set.AsNoTracking().Include(t => t.Movimientos).AsQueryable();
        if (cajaId.HasValue)
            query = query.Where(t => t.CajaId == cajaId.Value);
        if (soloAbiertos.HasValue)
            query = soloAbiertos.Value
                ? query.Where(t => t.Estado == EstadoTurno.Abierto)
                : query.Where(t => t.Estado == EstadoTurno.Cerrado);
        return await query.OrderByDescending(t => t.AperturaEn).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<MovimientoCaja>> ListarMovimientosAsync(
        DateOnly desde, DateOnly hasta, CancellationToken ct = default)
    {
        return await Set.AsNoTracking()
            .SelectMany(t => t.Movimientos)
            .Where(m => m.FechaValor >= desde && m.FechaValor <= hasta)
            .OrderBy(m => m.FechaValor)
            .ToListAsync(ct);
    }
}
