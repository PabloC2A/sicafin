using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class ResumenAnualRepositorio : RepositorioBase<ResumenAnual>, IResumenAnualRepositorio
{
    public ResumenAnualRepositorio(SicafinDbContext context) : base(context) { }

    public async Task<ResumenAnual?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(r => r.Id == id, ct);

    public async Task<ResumenAnual?> ObtenerAsync(int anio, string cuentaCodigo, string oficinaCodigo, CancellationToken ct = default)
    {
        var cuenta = (cuentaCodigo ?? string.Empty).Trim();
        var oficina = (oficinaCodigo ?? string.Empty).Trim();
        return await Set.FirstOrDefaultAsync(
            r => r.Anio == anio && r.CuentaCodigo == cuenta && r.OficinaCodigo == oficina, ct);
    }

    public async Task<IReadOnlyList<ResumenAnual>> ListarPorAnioAsync(int anio, CancellationToken ct = default) =>
        await Set.AsNoTracking()
            .Where(r => r.Anio == anio)
            .OrderBy(r => r.CuentaCodigo)
            .ToListAsync(ct);
}
