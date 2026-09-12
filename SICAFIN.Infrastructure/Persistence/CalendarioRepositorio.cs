using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class CalendarioRepositorio(SicafinDbContext context) : RepositorioBase<CalendarioLaboral>(context), ICalendarioRepositorio
{

    public async Task<CalendarioLaboral?> ObtenerUnicoAsync(CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(ct);
}
