using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Accounting;

internal sealed class CuentaContableRepositorio : RepositorioBase<CuentaContable>, ICuentaContableRepositorio
{
    public CuentaContableRepositorio(SicafinDbContext context) : base(context) { }

    public async Task<CuentaContable?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default)
    {
        return await Set.FirstOrDefaultAsync(c => c.Id == id, ct);
    }

    public async Task<CuentaContable?> ObtenerPorCodigoAsync(string codigo, CancellationToken ct = default)
    {
        codigo = CuentaContable.Normalizar(codigo);
        return await Set.FirstOrDefaultAsync(c => c.Codigo == codigo, ct);
    }

    public async Task<IReadOnlyList<CuentaContable>> ListarAsync(bool soloActivas = true, CancellationToken ct = default)
    {
        var query = Set.AsNoTracking();
        if (soloActivas)
            query = query.Where(c => c.Activa);

        return await query.OrderBy(c => c.Codigo).ToListAsync(ct);
    }
}
