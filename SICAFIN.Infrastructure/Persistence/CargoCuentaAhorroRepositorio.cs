using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class CargoCuentaAhorroRepositorio(SicafinDbContext context)
    : RepositorioBase<CargoCuentaAhorro>(context), ICargoCuentaAhorroRepositorio
{
    public async Task<CargoCuentaAhorro?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await Set.Include(c => c.Abonos).FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<IReadOnlyList<CargoCuentaAhorro>> ListarPorCuentaAsync(Guid cuentaId, CancellationToken ct = default) =>
        await Set
            .AsNoTracking()
            .Include(c => c.Abonos)
            .Where(c => c.CuentaId == cuentaId)
            .OrderBy(c => c.CreadoEn)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<CargoCuentaAhorro>> ListarActivosAsync(
        Guid cuentaId, MomentoCargo? momento = null, CancellationToken ct = default)
    {
        var consulta = Set.Include(c => c.Abonos)
            .Where(c => c.CuentaId == cuentaId && c.Estado == EstadoCargoCuenta.Activo);
        if (momento is { } m)
            consulta = consulta.Where(c => c.Momento == m);

        return await consulta.OrderBy(c => c.CreadoEn).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<CargoCuentaAhorro>> ListarVencidosAsync(DateOnly hoy, CancellationToken ct = default)
    {
        var activas = Contexto.CuentasAhorro
            .Where(a => a.Estado == EstadoCuentaAhorro.Activa)
            .Select(a => a.Id);

        return await Set.Include(c => c.Abonos)
            .Where(c => c.Estado == EstadoCargoCuenta.Activo
                && c.MontoPendiente > 0
                && c.FechaVencimiento != null
                && c.FechaVencimiento <= hoy
                && activas.Contains(c.CuentaId))
            .OrderBy(c => c.FechaVencimiento)
            .ThenBy(c => c.CreadoEn)
            .ToListAsync(ct);
    }
}
