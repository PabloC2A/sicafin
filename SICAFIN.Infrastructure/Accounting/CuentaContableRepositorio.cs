using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Accounting;

internal sealed class CuentaContableRepositorio : ICuentaContableRepositorio
{
    private readonly SicafinDbContext _context;

    public CuentaContableRepositorio(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<CuentaContable?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default)
    {
        return await _context.CuentasContables.FirstOrDefaultAsync(c => c.Id == id, ct);
    }

    public async Task<CuentaContable?> ObtenerPorCodigoAsync(string codigo, CancellationToken ct = default)
    {
        codigo = CuentaContable.Normalizar(codigo);
        return await _context.CuentasContables.FirstOrDefaultAsync(c => c.Codigo == codigo, ct);
    }

    public async Task AgregarAsync(CuentaContable cuenta, CancellationToken ct = default)
    {
        await _context.CuentasContables.AddAsync(cuenta, ct);
    }

    public void Actualizar(CuentaContable cuenta)
    {
        _context.CuentasContables.Update(cuenta);
    }

    public async Task<IReadOnlyList<CuentaContable>> ListarAsync(bool soloActivas = true, CancellationToken ct = default)
    {
        var query = _context.CuentasContables.AsQueryable();
        if (soloActivas)
            query = query.Where(c => c.Activa);

        return await query.OrderBy(c => c.Codigo).ToListAsync(ct);
    }
}
