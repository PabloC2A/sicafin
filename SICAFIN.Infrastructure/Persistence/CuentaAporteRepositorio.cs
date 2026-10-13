using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Aportes;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class CuentaAporteRepositorio(SicafinDbContext context) : RepositorioBase<CuentaAporte>(context), ICuentaAporteRepositorio
{
    public async Task<CuentaAporte?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await Set.Include(c => c.Movimientos).FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<CuentaAporte?> ObtenerPorNumeroAsync(string numeroCuenta, CancellationToken ct = default)
    {
        var n = (numeroCuenta ?? string.Empty).Trim();
        return await Set.Include(c => c.Movimientos).FirstOrDefaultAsync(c => c.NumeroCuenta == n, ct);
    }

    public async Task<IReadOnlyList<CuentaAporte>> ListarPorClienteAsync(Guid clienteId, CancellationToken ct = default) =>
        await Set
            .AsNoTracking()
            .Include(c => c.Movimientos)
            .Where(c => c.ClienteId == clienteId)
            .OrderBy(c => c.FechaApertura)
            .ToListAsync(ct);

    public async Task<bool> ExisteDividendoDelEjercicioAsync(int ejercicio, CancellationToken ct = default) =>
        await Set.AsNoTracking().AnyAsync(
            c => c.Movimientos.Any(m => m.Tipo == TipoMovimientoAporte.Dividendo && m.Ejercicio == ejercicio), ct);

    // Sin AsNoTracking: el reparto de excedentes muta las cuentas y guarda sus movimientos owned.
    public async Task<IReadOnlyList<CuentaAporte>> ListarActivasAsync(CancellationToken ct = default) =>
        await Set
            .Where(c => c.Estado == EstadoCuentaAporte.Activa)
            .ToListAsync(ct);
}
