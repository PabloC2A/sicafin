using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class ServicioExternoRepositorio : IServicioExternoRepositorio
{
    private readonly SicafinDbContext _context;

    public ServicioExternoRepositorio(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<ServicioExterno?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await _context.ServiciosExternos.FirstOrDefaultAsync(s => s.Id == id, ct);

    public async Task<ServicioExterno?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default)
    {
        var n = (nombre ?? string.Empty).Trim();
        return await _context.ServiciosExternos.FirstOrDefaultAsync(s => s.Nombre == n, ct);
    }

    public async Task<IReadOnlyList<ServicioExterno>> ListarAsync(bool soloHabilitados = false, CancellationToken ct = default)
    {
        var query = _context.ServiciosExternos.AsQueryable();
        if (soloHabilitados)
            query = query.Where(s => s.Habilitado);
        return await query.OrderBy(s => s.Nombre).ToListAsync(ct);
    }

    public async Task AgregarAsync(ServicioExterno servicio, CancellationToken ct = default) =>
        await _context.ServiciosExternos.AddAsync(servicio, ct);

    public void Actualizar(ServicioExterno servicio) =>
        _context.ServiciosExternos.Update(servicio);
}
