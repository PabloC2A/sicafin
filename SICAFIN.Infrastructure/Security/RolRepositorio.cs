using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Security;

internal sealed class RolRepositorio : IRolRepositorio
{
    private readonly SicafinDbContext _context;

    public RolRepositorio(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<Rol?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default)
    {
        return await _context.Roles.FirstOrDefaultAsync(r => r.Id == id, ct);
    }

    public async Task<Rol?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default)
    {
        return await _context.Roles.FirstOrDefaultAsync(r => r.Nombre == nombre, ct);
    }

    public async Task AgregarAsync(Rol rol, CancellationToken ct = default)
    {
        await _context.Roles.AddAsync(rol, ct);
    }

    public void Actualizar(Rol rol)
    {
        _context.Roles.Update(rol);
    }

    public async Task<IReadOnlyList<Rol>> ObtenerTodosAsync(CancellationToken ct = default)
    {
        return await _context.Roles.OrderBy(r => r.Nombre).ToListAsync(ct);
    }
}
