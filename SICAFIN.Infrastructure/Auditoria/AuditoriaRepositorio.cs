using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Auditoria;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Auditoria;

internal sealed class AuditoriaRepositorio(SicafinDbContext context) : RepositorioBase<AuditoriaComando>(context), IAuditoriaRepositorio
{

    public async Task<IReadOnlyList<AuditoriaComando>> ListarAsync(DateOnly desde, DateOnly hasta, CancellationToken ct = default)
    {
        return await Set.AsNoTracking()
            .Where(a => a.FechaOperativa >= desde && a.FechaOperativa <= hasta)
            .OrderBy(a => a.FechaOperativa)
            .ThenBy(a => a.CreadoEn)
            .ToListAsync(ct);
    }
}
