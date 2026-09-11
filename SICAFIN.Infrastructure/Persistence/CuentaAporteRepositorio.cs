using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Aportes;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class CuentaAporteRepositorio : RepositorioBase<CuentaAporte>, ICuentaAporteRepositorio
{
    public CuentaAporteRepositorio(SicafinDbContext context) : base(context) { }

    public async Task<CuentaAporte?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<CuentaAporte?> ObtenerPorNumeroAsync(string numeroCuenta, CancellationToken ct = default)
    {
        var n = (numeroCuenta ?? string.Empty).Trim();
        return await Set.FirstOrDefaultAsync(c => c.NumeroCuenta == n, ct);
    }

    public async Task<IReadOnlyList<CuentaAporte>> ListarPorClienteAsync(Guid clienteId, CancellationToken ct = default) =>
        await Set
            .AsNoTracking()
            .Where(c => c.ClienteId == clienteId)
            .OrderBy(c => c.FechaApertura)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<CuentaAporte>> ListarActivasAsync(CancellationToken ct = default) =>
        await Set
            .AsNoTracking()
            .Where(c => c.Estado == EstadoCuentaAporte.Activa)
            .ToListAsync(ct);
}
