using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Accounting;

internal sealed class PeriodoRepositorio : IPeriodoRepositorio
{
    private readonly SicafinDbContext _context;

    public PeriodoRepositorio(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<PeriodoContable?> ObtenerAsync(int anio, int mes, CancellationToken ct = default)
    {
        return await _context.PeriodosContables
            .FirstOrDefaultAsync(p => p.Anio == anio && p.Mes == mes, ct);
    }

    public async Task AgregarAsync(PeriodoContable periodo, CancellationToken ct = default)
    {
        await _context.PeriodosContables.AddAsync(periodo, ct);
    }

    public void Actualizar(PeriodoContable periodo)
    {
        _context.PeriodosContables.Update(periodo);
    }

    public async Task<IReadOnlyList<PeriodoContable>> ListarAsync(CancellationToken ct = default)
    {
        return await _context.PeriodosContables
            .OrderBy(p => p.Anio)
            .ThenBy(p => p.Mes)
            .ToListAsync(ct);
    }
}
