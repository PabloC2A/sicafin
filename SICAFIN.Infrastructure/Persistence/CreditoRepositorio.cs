using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class CreditoRepositorio(SicafinDbContext context)
    : RepositorioBase<Credito>(context), ICreditoRepositorio
{
    private IQueryable<Credito> ConAgregados() => Set
        .AsSplitQuery()
        .Include(c => c.Cuotas.OrderBy(q => q.Numero))
        .Include(c => c.Garantes)
        .Include(c => c.Garantias)
        .Include(c => c.Transacciones.OrderBy(t => t.Secuencia))
        .Include(c => c.Cargos);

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

    public async Task<IReadOnlyList<Credito>> ListarActivosAsync(CancellationToken ct = default) =>
        await Set.AsNoTracking()
            .Include(c => c.Cuotas)
            .Where(c => c.Estado == EstadoCredito.Activo)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Credito>> ListarActivosPorOficialAsync(Guid oficialId, CancellationToken ct = default) =>
        await Set.AsNoTracking()
            .Include(c => c.Cuotas)
            .Where(c => c.Estado == EstadoCredito.Activo && c.OficialId == oficialId)
            .ToListAsync(ct);
}
