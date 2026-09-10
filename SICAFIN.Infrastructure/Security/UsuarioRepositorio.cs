using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Security;

internal sealed class UsuarioRepositorio : IUsuarioRepositorio
{
    private readonly SicafinDbContext _context;

    public UsuarioRepositorio(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<Usuario?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default)
    {
        return await _context.Usuarios.FirstOrDefaultAsync(u => u.Id == id, ct);
    }

    public async Task<Usuario?> ObtenerPorCodigoAsync(string codigo, CancellationToken ct = default)
    {
        return await _context.Usuarios.FirstOrDefaultAsync(u => u.Codigo == codigo, ct);
    }

    public async Task AgregarAsync(Usuario usuario, CancellationToken ct = default)
    {
        await _context.Usuarios.AddAsync(usuario, ct);
    }

    public void Actualizar(Usuario usuario)
    {
        _context.Usuarios.Update(usuario);
    }

    public async Task<IReadOnlyList<Usuario>> ObtenerTodosAsync(CancellationToken ct = default)
    {
        return await _context.Usuarios.OrderBy(u => u.Codigo).ToListAsync(ct);
    }
}
