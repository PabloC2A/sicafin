using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class ConfiguracionRepositorio : IConfiguracionRepositorio
{
    private readonly SicafinDbContext _context;

    public ConfiguracionRepositorio(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<ConfiguracionSistema?> ObtenerPorClaveAsync(string clave, CancellationToken ct = default)
    {
        var c = (clave ?? string.Empty).Trim().ToUpperInvariant();
        return await _context.Configuraciones.FirstOrDefaultAsync(x => x.Clave == c, ct);
    }

    public async Task<IReadOnlyList<ConfiguracionSistema>> ListarAsync(CancellationToken ct = default) =>
        await _context.Configuraciones.OrderBy(x => x.Clave).ToListAsync(ct);

    public async Task AgregarAsync(ConfiguracionSistema configuracion, CancellationToken ct = default) =>
        await _context.Configuraciones.AddAsync(configuracion, ct);

    public void Actualizar(ConfiguracionSistema configuracion) =>
        _context.Configuraciones.Update(configuracion);
}
