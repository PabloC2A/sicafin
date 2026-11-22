using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Inicio;
using SICAFIN.Domain.Caja;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class TurnoCajaRepositorio(SicafinDbContext context) : RepositorioBase<TurnoCaja>(context),
    ITurnoCajaRepositorio, IFlujoCajaInicioConsulta, ISupervisionCajaInicioConsulta
{
    public async Task<SupervisionCajaInicioDto> ObtenerAsync(AgenciaInicioDto agencia, DateTime inicioDiaUtc, CancellationToken ct)
    {
        var resultado = await (
            from caja in Contexto.Cajas.AsNoTracking()
            where caja.SucursalId == agencia.Id
            join turno in Set.AsNoTracking() on caja.Id equals turno.CajaId
            where turno.Estado == EstadoTurno.Abierto
            select turno.AperturaEn)
            .GroupBy(_ => 1)
            .Select(g => new { Abiertos = g.Count(), Anteriores = g.Count(apertura => apertura < inicioDiaUtc) })
            .SingleOrDefaultAsync(ct);

        return new SupervisionCajaInicioDto(agencia.Nombre, resultado?.Abiertos ?? 0, resultado?.Anteriores ?? 0);
    }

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

    private IQueryable<MovimientoCaja> MovimientosEn(DateOnly desde, DateOnly hasta, Guid? cajaId = null)
    {
        var turnos = Set.AsNoTracking();
        if (cajaId.HasValue) turnos = turnos.Where(t => t.CajaId == cajaId.Value);
        return turnos.SelectMany(t => t.Movimientos)
            .Where(m => m.FechaValor >= desde && m.FechaValor <= hasta);
    }

    public async Task<IReadOnlyList<MovimientoCaja>> ListarMovimientosAsync(
        DateOnly desde, DateOnly hasta, CancellationToken ct = default)
        => await MovimientosEn(desde, hasta)
            .OrderBy(m => m.FechaValor)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<ResumenCajaDiaInicioDto>> ResumirInstitucionalAsync(
        DateOnly desde, DateOnly hasta, CancellationToken ct)
    {
        // SQLite suma el importe como decimal. La salida invierte el signo del monto;
        // los ajustes conservan el signo con el que se registraron.
        var grupos = await MovimientosEn(desde, hasta)
            .GroupBy(m => new { m.FechaValor, EsSalida = m.Tipo == TipoMovimientoCaja.Salida, Negativo = m.Monto < 0m })
            .Select(g => new { g.Key.FechaValor, g.Key.EsSalida, g.Key.Negativo, Monto = g.Sum(m => m.Monto) })
            .ToListAsync(ct);

        return grupos.GroupBy(g => g.FechaValor).OrderBy(g => g.Key)
            .Select(g => new ResumenCajaDiaInicioDto(g.Key,
                g.Where(m => m.EsSalida == m.Negativo).Sum(m => Math.Abs(m.Monto)),
                g.Where(m => m.EsSalida != m.Negativo).Sum(m => Math.Abs(m.Monto))))
            .ToArray();
    }

    public async Task<IReadOnlyList<FlujoDiarioInicioDto>> ResumirOperacionesDeCajaAsync(
        Guid cajaId, DateOnly desde, DateOnly hasta, CancellationToken ct)
    {
        var grupos = await MovimientosEn(desde, hasta, cajaId)
            .Where(m => m.Tipo == TipoMovimientoCaja.Entrada || m.Tipo == TipoMovimientoCaja.Salida)
            .GroupBy(m => new { m.FechaValor, m.Tipo })
            .Select(g => new { g.Key.FechaValor, g.Key.Tipo, Monto = g.Sum(m => m.Monto) })
            .ToListAsync(ct);

        return grupos.GroupBy(g => g.FechaValor).OrderBy(g => g.Key)
            .Select(g => new FlujoDiarioInicioDto(g.Key,
                g.Sum(m => m.Tipo == TipoMovimientoCaja.Salida ? -m.Monto : m.Monto)))
            .ToArray();
    }
}
