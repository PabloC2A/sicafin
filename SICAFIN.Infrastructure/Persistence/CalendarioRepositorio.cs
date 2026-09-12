using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class CalendarioRepositorio : RepositorioBase<CalendarioLaboral>, ICalendarioRepositorio
{
    public CalendarioRepositorio(SicafinDbContext context) : base(context) { }

    public async Task<CalendarioLaboral?> ObtenerUnicoAsync(CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(ct);
}
