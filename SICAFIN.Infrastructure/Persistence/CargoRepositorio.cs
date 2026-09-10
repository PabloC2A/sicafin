using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class CargoRepositorio : ICargoRepositorio
{
    private readonly SicafinDbContext _context;

    public CargoRepositorio(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<Cargo?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await _context.Cargos.FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<Cargo?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default)
    {
        var n = (nombre ?? string.Empty).Trim();
        return await _context.Cargos.FirstOrDefaultAsync(c => c.Nombre == n, ct);
    }

    public async Task<IReadOnlyList<Cargo>> ListarAsync(bool soloActivos = false, CancellationToken ct = default)
    {
        var query = _context.Cargos.AsQueryable();
        if (soloActivos)
            query = query.Where(c => c.Activo);
        return await query.OrderBy(c => c.Nombre).ToListAsync(ct);
    }

    public async Task AgregarAsync(Cargo cargo, CancellationToken ct = default) =>
        await _context.Cargos.AddAsync(cargo, ct);

    public void Actualizar(Cargo cargo) =>
        _context.Cargos.Update(cargo);
}
