using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Auditoria;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Auditoria;

internal sealed class AuditoriaRepositorio : IAuditoriaRepositorio
{
    private readonly SicafinDbContext _context;

    public AuditoriaRepositorio(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task AgregarAsync(AuditoriaComando registro, CancellationToken ct = default)
    {
        await _context.AuditoriaComandos.AddAsync(registro, ct);
    }

    public async Task<IReadOnlyList<AuditoriaComando>> ListarAsync(DateOnly desde, DateOnly hasta, CancellationToken ct = default)
    {
        return await _context.AuditoriaComandos
            .Where(a => a.FechaOperativa >= desde && a.FechaOperativa <= hasta)
            .OrderBy(a => a.FechaOperativa)
            .ThenBy(a => a.CreadoEn)
            .ToListAsync(ct);
    }
}
