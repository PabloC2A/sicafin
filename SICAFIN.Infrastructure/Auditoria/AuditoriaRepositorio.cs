using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Auditoria;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Auditoria;

internal sealed class AuditoriaRepositorio : RepositorioBase<AuditoriaComando>, IAuditoriaRepositorio
{
    public AuditoriaRepositorio(SicafinDbContext context) : base(context) { }

    public async Task<IReadOnlyList<AuditoriaComando>> ListarAsync(DateOnly desde, DateOnly hasta, CancellationToken ct = default)
    {
        return await Set.AsNoTracking()
            .Where(a => a.FechaOperativa >= desde && a.FechaOperativa <= hasta)
            .OrderBy(a => a.FechaOperativa)
            .ThenBy(a => a.CreadoEn)
            .ToListAsync(ct);
    }
}
