using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class CreditoRepositorio : ICreditoRepositorio
{
    private readonly SicafinDbContext _context;

    public CreditoRepositorio(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<Credito?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await _context.Creditos.FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<Credito?> ObtenerPorNumeroAsync(string numeroCredito, CancellationToken ct = default)
    {
        var n = (numeroCredito ?? string.Empty).Trim();
        return await _context.Creditos.FirstOrDefaultAsync(c => c.NumeroCredito == n, ct);
    }

    public async Task<IReadOnlyList<Credito>> ListarPorClienteAsync(Guid clienteId, CancellationToken ct = default) =>
        await _context.Creditos
            .Where(c => c.ClienteId == clienteId)
            .OrderBy(c => c.FechaSolicitud)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Credito>> ListarActivosAsync(CancellationToken ct = default) =>
        await _context.Creditos
            .Where(c => c.Estado == EstadoCredito.Activo)
            .ToListAsync(ct);

    public async Task AgregarAsync(Credito credito, CancellationToken ct = default) =>
        await _context.Creditos.AddAsync(credito, ct);

    public void Actualizar(Credito credito) =>
        _context.Creditos.Update(credito);
}
