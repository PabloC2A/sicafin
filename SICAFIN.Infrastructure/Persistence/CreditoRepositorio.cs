using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class CreditoRepositorio : RepositorioBase<Credito>, ICreditoRepositorio
{
    public CreditoRepositorio(SicafinDbContext context) : base(context) { }

    public async Task<Credito?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await Set.AsSplitQuery().FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<Credito?> ObtenerPorNumeroAsync(string numeroCredito, CancellationToken ct = default)
    {
        var n = (numeroCredito ?? string.Empty).Trim();
        return await Set.AsSplitQuery().FirstOrDefaultAsync(c => c.NumeroCredito == n, ct);
    }

    public async Task<IReadOnlyList<Credito>> ListarPorClienteAsync(Guid clienteId, CancellationToken ct = default) =>
        await Set.AsNoTracking()
            .Where(c => c.ClienteId == clienteId)
            .OrderBy(c => c.FechaSolicitud)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Credito>> ListarActivosAsync(CancellationToken ct = default) =>
        await Set.AsNoTracking()
            .Where(c => c.Estado == EstadoCredito.Activo)
            .ToListAsync(ct);
}
