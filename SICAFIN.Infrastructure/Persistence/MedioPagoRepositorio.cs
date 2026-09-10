using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class MedioPagoRepositorio : IMedioPagoRepositorio
{
    private readonly SicafinDbContext _context;

    public MedioPagoRepositorio(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<MedioPago?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await _context.MediosPago.FirstOrDefaultAsync(m => m.Id == id, ct);

    public async Task<MedioPago?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default)
    {
        var n = (nombre ?? string.Empty).Trim();
        return await _context.MediosPago.FirstOrDefaultAsync(m => m.Nombre == n, ct);
    }

    public async Task<IReadOnlyList<MedioPago>> ListarAsync(bool soloActivos = false, CancellationToken ct = default)
    {
        var query = _context.MediosPago.AsQueryable();
        if (soloActivos)
            query = query.Where(m => m.Activo);
        return await query.OrderBy(m => m.Orden).ThenBy(m => m.Nombre).ToListAsync(ct);
    }

    public async Task AgregarAsync(MedioPago medioPago, CancellationToken ct = default) =>
        await _context.MediosPago.AddAsync(medioPago, ct);

    public void Actualizar(MedioPago medioPago) =>
        _context.MediosPago.Update(medioPago);
}
