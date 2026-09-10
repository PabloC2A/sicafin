using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Ahorros;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class CuentaAhorroRepositorio : ICuentaAhorroRepositorio
{
    private readonly SicafinDbContext _context;

    public CuentaAhorroRepositorio(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<CuentaAhorro?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await _context.CuentasAhorro.FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<CuentaAhorro?> ObtenerPorNumeroAsync(string numeroCuenta, CancellationToken ct = default)
    {
        var n = (numeroCuenta ?? string.Empty).Trim();
        return await _context.CuentasAhorro.FirstOrDefaultAsync(c => c.NumeroCuenta == n, ct);
    }

    public async Task<IReadOnlyList<CuentaAhorro>> ListarPorClienteAsync(Guid clienteId, CancellationToken ct = default) =>
        await _context.CuentasAhorro
            .Where(c => c.ClienteId == clienteId)
            .OrderBy(c => c.FechaApertura)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<CuentaAhorro>> ListarActivasAsync(CancellationToken ct = default) =>
        await _context.CuentasAhorro
            .Where(c => c.Estado == EstadoCuentaAhorro.Activa)
            .ToListAsync(ct);

    public async Task AgregarAsync(CuentaAhorro cuenta, CancellationToken ct = default) =>
        await _context.CuentasAhorro.AddAsync(cuenta, ct);

    public void Actualizar(CuentaAhorro cuenta) =>
        _context.CuentasAhorro.Update(cuenta);
}
