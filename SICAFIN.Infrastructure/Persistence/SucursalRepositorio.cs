using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class SucursalRepositorio : RepositorioBase<Sucursal>, ISucursalRepositorio
{
    public SucursalRepositorio(SicafinDbContext context) : base(context) { }

    public async Task<Sucursal?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default)
    {
        return await Set.FirstOrDefaultAsync(s => s.Id == id, ct);
    }

    public async Task<Sucursal?> ObtenerPorCodigoAsync(string codigo, CancellationToken ct = default)
    {
        return await Set.FirstOrDefaultAsync(s => s.Codigo == codigo, ct);
    }

    public async Task<IReadOnlyList<Sucursal>> ObtenerTodasAsync(CancellationToken ct = default)
    {
        return await Set.AsNoTracking().OrderBy(s => s.Nombre).ToListAsync(ct);
    }
}
