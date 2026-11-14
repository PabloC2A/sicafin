using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class CreditoRepositorio(SicafinDbContext context)
    : RepositorioBase<Credito>(context), ICreditoRepositorio
{
    private IQueryable<Credito> ConAgregados() => Set
        .AsSplitQuery()
        .Include(c => c.Cuotas.OrderBy(q => q.Numero))
        .Include(c => c.CuotasRetiradas.OrderBy(q => q.Numero))
        .Include(c => c.Garantes.OrderBy(g => g.Id))
        .Include(c => c.Garantias.OrderBy(g => g.Descripcion))
        .Include(c => c.Transacciones.OrderBy(t => t.Secuencia))
        // Orden determinista para la selección por índice (estable por consulta).
        .Include(c => c.Cargos.OrderBy(x => x.Id));

    public async Task<Credito?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await ConAgregados().FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<Credito?> ObtenerPorNumeroAsync(string numeroCredito, CancellationToken ct = default)
    {
        var n = (numeroCredito ?? string.Empty).Trim();
        return await ConAgregados().FirstOrDefaultAsync(c => c.NumeroCredito == n, ct);
    }

    public async Task<IReadOnlyList<Credito>> ListarPorClienteAsync(Guid clienteId, CancellationToken ct = default) =>
        await Set.AsNoTracking()
            .Where(c => c.ClienteId == clienteId)
            .OrderBy(c => c.FechaSolicitud)
            .ToListAsync(ct);

    // Los procesos de provisión modifican estos agregados. Mantener una instancia por identidad
    // evita conflictos al recalcular después de consultar o cobrar un crédito en el mismo contexto.
    public async Task<IReadOnlyList<Credito>> ListarActivosAsync(CancellationToken ct = default) =>
        await Set.AsTracking()
            .Include(c => c.Cuotas.OrderBy(q => q.Numero))
            .Where(c => c.Estado == EstadoCredito.Activo)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Credito>> ListarConProvisionNoActivaAsync(CancellationToken ct = default) =>
        await Set.AsTracking()
            .Include(c => c.Cuotas.OrderBy(q => q.Numero))
            .Where(c => c.Estado != EstadoCredito.Activo && c.ProvisionAcumulada != 0)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Credito>> ListarActivosPorOficialAsync(Guid oficialId, CancellationToken ct = default) =>
        await Set.AsNoTracking()
            .Include(c => c.Cuotas.OrderBy(q => q.Numero))
            .Where(c => c.Estado == EstadoCredito.Activo && c.OficialId == oficialId)
            .ToListAsync(ct);
}
