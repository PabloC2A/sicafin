using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class GrupoImpuestoRepositorio : IGrupoImpuestoRepositorio
{
    private readonly SicafinDbContext _context;

    public GrupoImpuestoRepositorio(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<GrupoImpuesto?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await _context.GruposImpuestos.FirstOrDefaultAsync(g => g.Id == id, ct);

    public async Task<GrupoImpuesto?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default)
    {
        var n = (nombre ?? string.Empty).Trim();
        return await _context.GruposImpuestos.FirstOrDefaultAsync(g => g.Nombre == n, ct);
    }

    public async Task<IReadOnlyList<GrupoImpuesto>> ListarAsync(bool soloActivos = false, CancellationToken ct = default)
    {
        var query = _context.GruposImpuestos.AsQueryable();
        if (soloActivos)
            query = query.Where(g => g.Activo);
        return await query.OrderBy(g => g.Nombre).ToListAsync(ct);
    }

    public async Task AgregarAsync(GrupoImpuesto grupo, CancellationToken ct = default) =>
        await _context.GruposImpuestos.AddAsync(grupo, ct);

    public void Actualizar(GrupoImpuesto grupo) =>
        _context.GruposImpuestos.Update(grupo);
}
