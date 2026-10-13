using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Infrastructure.Persistence.Contabilidad;

internal sealed class CuentaContableRepositorio(SicafinDbContext context)
    : RepositorioBase<CuentaContable>(context), ICuentaContableRepositorio
{
    public async Task<CuentaContable?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(c => c.Id == id, ct);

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

    public async Task<bool> EstaAsignadaAMapeoAsync(string codigo, CancellationToken ct = default)
    {
        codigo = CuentaContable.Normalizar(codigo);

        return await Contexto.MapeosRolProducto.AnyAsync(m => m.CuentaCodigo == codigo, ct)
            || await Contexto.MapeosRolCredito.AnyAsync(m => m.CuentaCodigo == codigo, ct)
            || await Contexto.MapeosRolAporte.AnyAsync(m => m.CuentaCodigo == codigo, ct)
            || await Contexto.MapeosActividadFinanciera.AnyAsync(m => m.CuentaCodigo == codigo, ct)
            // Cuenta de ingreso propia de un cargo y cuentas de los tramos de impuesto: también asientan.
            || await Contexto.Cargos.AnyAsync(c => c.CuentaIngresoCodigo == codigo, ct)
            || await Contexto.GruposImpuestos.AnyAsync(
                g => g.Tramos.Any(t => t.CuentaDebeCodigo == codigo || t.CuentaHaberCodigo == codigo), ct);
    }
}
