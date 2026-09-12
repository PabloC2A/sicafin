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

    public async Task<IReadOnlyList<CuentaAhorro>> ListarActivasAsync(CancellationToken ct = default) =>
        await Set
            .AsNoTracking()
            .Where(c => c.Estado == EstadoCuentaAhorro.Activa)
            .ToListAsync(ct);
}
