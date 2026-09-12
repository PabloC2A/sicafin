using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class ConfiguracionRepositorio : RepositorioBase<ConfiguracionSistema>, IConfiguracionRepositorio
{
    public ConfiguracionRepositorio(SicafinDbContext context) : base(context) { }

    public async Task<ConfiguracionSistema?> ObtenerPorClaveAsync(string clave, CancellationToken ct = default)
    {
        var c = (clave ?? string.Empty).Trim().ToUpperInvariant();
        return await Set.FirstOrDefaultAsync(x => x.Clave == c, ct);
    }

    public async Task<IReadOnlyList<ConfiguracionSistema>> ListarAsync(CancellationToken ct = default) =>
        await Set.AsNoTracking().OrderBy(x => x.Clave).ToListAsync(ct);
}
