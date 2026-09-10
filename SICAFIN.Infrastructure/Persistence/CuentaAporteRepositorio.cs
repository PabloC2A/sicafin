using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Aportes;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class CuentaAporteRepositorio : ICuentaAporteRepositorio
{
    private readonly SicafinDbContext _context;

    public CuentaAporteRepositorio(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<CuentaAporte?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await _context.CuentasAporte.FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<CuentaAporte?> ObtenerPorNumeroAsync(string numeroCuenta, CancellationToken ct = default)
    {
        var n = (numeroCuenta ?? string.Empty).Trim();
        return await _context.CuentasAporte.FirstOrDefaultAsync(c => c.NumeroCuenta == n, ct);
    }

    public async Task<IReadOnlyList<CuentaAporte>> ListarPorClienteAsync(Guid clienteId, CancellationToken ct = default) =>
        await _context.CuentasAporte
            .Where(c => c.ClienteId == clienteId)
            .OrderBy(c => c.FechaApertura)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<CuentaAporte>> ListarActivasAsync(CancellationToken ct = default) =>
        await _context.CuentasAporte
            .Where(c => c.Estado == EstadoCuentaAporte.Activa)
            .ToListAsync(ct);

    public async Task AgregarAsync(CuentaAporte cuenta, CancellationToken ct = default) =>
        await _context.CuentasAporte.AddAsync(cuenta, ct);

    public void Actualizar(CuentaAporte cuenta) =>
        _context.CuentasAporte.Update(cuenta);
}
