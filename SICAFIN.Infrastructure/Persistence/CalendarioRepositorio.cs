using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class CalendarioRepositorio : ICalendarioRepositorio
{
    private readonly SicafinDbContext _context;

    public CalendarioRepositorio(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<CalendarioLaboral?> ObtenerUnicoAsync(CancellationToken ct = default) =>
        await _context.Calendario.FirstOrDefaultAsync(ct);

    public async Task AgregarAsync(CalendarioLaboral calendario, CancellationToken ct = default) =>
        await _context.Calendario.AddAsync(calendario, ct);

    public void Actualizar(CalendarioLaboral calendario) =>
        _context.Calendario.Update(calendario);
}
