using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Security;

internal sealed class RolRepositorio : RepositorioBase<Rol>, IRolRepositorio
{
    public RolRepositorio(SicafinDbContext context) : base(context) { }

    public async Task<Rol?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default)
    {
        return await Set.FirstOrDefaultAsync(r => r.Id == id, ct);
    }

    public async Task<Rol?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default)
    {
        return await Set.FirstOrDefaultAsync(r => r.Nombre == nombre, ct);
    }

    public async Task<IReadOnlyList<Rol>> ObtenerTodosAsync(CancellationToken ct = default)
    {
        return await Set.AsNoTracking().OrderBy(r => r.Nombre).ToListAsync(ct);
    }
}
