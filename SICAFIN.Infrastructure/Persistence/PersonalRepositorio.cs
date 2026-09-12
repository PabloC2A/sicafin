using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Personal;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class PersonalRepositorio : RepositorioBase<Personal>, IPersonalRepositorio
{
    public PersonalRepositorio(SicafinDbContext context) : base(context) { }

    public async Task<Personal?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task<Personal?> ObtenerPorCedulaAsync(string cedula, CancellationToken ct = default)
    {
        var c = (cedula ?? string.Empty).Trim();
        return await Set.FirstOrDefaultAsync(p => p.Cedula == c, ct);
    }

    public async Task<Personal?> ObtenerPorCelularAsync(string celular, CancellationToken ct = default)
    {
        var c = (celular ?? string.Empty).Trim();
        return await Set.FirstOrDefaultAsync(p => p.Celular == c, ct);
    }

    public async Task<IReadOnlyList<Personal>> ListarAsync(
        bool soloActivos = false, bool soloOficiales = false, CancellationToken ct = default)
    {
        var query = Set.AsNoTracking().AsQueryable();
        if (soloActivos)
            query = query.Where(p => p.Activo);
        if (soloOficiales)
            query = query.Where(p => p.EsOficialCredito);
        return await query.OrderBy(p => p.Apellidos).ThenBy(p => p.Nombres).ToListAsync(ct);
    }
}
