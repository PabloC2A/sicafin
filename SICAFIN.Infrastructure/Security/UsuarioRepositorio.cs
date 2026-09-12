using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Security;

internal sealed class UsuarioRepositorio : RepositorioBase<Usuario>, IUsuarioRepositorio
{
    public UsuarioRepositorio(SicafinDbContext context) : base(context) { }

    public async Task<Usuario?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default)
    {
        return await Set.FirstOrDefaultAsync(u => u.Id == id, ct);
    }

    public async Task<Usuario?> ObtenerPorCodigoAsync(string codigo, CancellationToken ct = default)
    {
        return await Set.FirstOrDefaultAsync(u => u.Codigo == codigo, ct);
    }

    public async Task<IReadOnlyList<Usuario>> ObtenerTodosAsync(CancellationToken ct = default)
    {
        return await Set.AsNoTracking().OrderBy(u => u.Codigo).ToListAsync(ct);
    }
}
