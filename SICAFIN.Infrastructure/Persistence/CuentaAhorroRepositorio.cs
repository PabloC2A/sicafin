using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Ahorros;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class CuentaAhorroRepositorio(SicafinDbContext context) : RepositorioBase<CuentaAhorro>(context), ICuentaAhorroRepositorio
{
    public async Task<CuentaAhorro?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await Set.Include(c => c.Movimientos).FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<CuentaAhorro?> ObtenerPorNumeroAsync(string numeroCuenta, CancellationToken ct = default)
    {
        var n = (numeroCuenta ?? string.Empty).Trim();
        return await Set.Include(c => c.Movimientos).FirstOrDefaultAsync(c => c.NumeroCuenta == n, ct);
    }

    public async Task<IReadOnlyList<CuentaAhorro>> ListarPorClienteAsync(Guid clienteId, CancellationToken ct = default) =>
        await Set
            .AsNoTracking()
            .Include(c => c.Movimientos)
            .Where(c => c.ClienteId == clienteId)
            .OrderBy(c => c.FechaApertura)
            .ToListAsync(ct);

    // Sin AsNoTracking: el lote muta las cuentas y guarda sus movimientos owned;
    // desligadas, EF deja los movimientos nuevos sin persistir. Con movimientos:
    // el devengo y el abono leen el libro, y sin Include calcularían sobre vacío.
    public async Task<IReadOnlyList<CuentaAhorro>> ListarActivasAsync(CancellationToken ct = default) =>
        await Set
            .Include(c => c.Movimientos)
            .Where(c => c.Estado == EstadoCuentaAhorro.Activa)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<CuentaAhorro>> ListarPorEstadosAsync(
        IReadOnlyCollection<EstadoCuentaAhorro> estados, CancellationToken ct = default) =>
        await Set
            .AsNoTracking()
            .Where(c => estados.Contains(c.Estado))
            .OrderBy(c => c.FechaSolicitud)
            .ThenBy(c => c.NumeroCuenta)
            .ToListAsync(ct);
}
