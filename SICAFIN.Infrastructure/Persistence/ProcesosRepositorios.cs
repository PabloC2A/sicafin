using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class ProcesoProgramadoRepositorio : IProcesoProgramadoRepositorio
{
    private readonly SicafinDbContext _context;

    public ProcesoProgramadoRepositorio(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<ProcesoProgramado?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await _context.ProcesosProgramados.FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task<ProcesoProgramado?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default)
    {
        var n = (nombre ?? string.Empty).Trim().ToUpperInvariant();
        return await _context.ProcesosProgramados.FirstOrDefaultAsync(p => p.Nombre == n, ct);
    }

    public async Task<IReadOnlyList<ProcesoProgramado>> ListarAsync(bool soloActivos = false, CancellationToken ct = default)
    {
        var query = _context.ProcesosProgramados.AsQueryable();
        if (soloActivos)
            query = query.Where(p => p.Activo);
        return await query.OrderBy(p => p.Nombre).ToListAsync(ct);
    }

    public async Task AgregarAsync(ProcesoProgramado proceso, CancellationToken ct = default) =>
        await _context.ProcesosProgramados.AddAsync(proceso, ct);

    public void Actualizar(ProcesoProgramado proceso) =>
        _context.ProcesosProgramados.Update(proceso);
}

internal sealed class EjecucionProcesoRepositorio : IEjecucionProcesoRepositorio
{
    private readonly SicafinDbContext _context;

    public EjecucionProcesoRepositorio(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<EjecucionProceso?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await _context.EjecucionesProceso.FirstOrDefaultAsync(e => e.Id == id, ct);

    public async Task<IReadOnlyList<EjecucionProceso>> ListarPorProcesoAsync(Guid procesoId, int tope = 50, CancellationToken ct = default) =>
        await _context.EjecucionesProceso
            .Where(e => e.ProcesoId == procesoId)
            .OrderByDescending(e => e.Inicio)
            .Take(tope)
            .ToListAsync(ct);

    public async Task AgregarAsync(EjecucionProceso ejecucion, CancellationToken ct = default) =>
        await _context.EjecucionesProceso.AddAsync(ejecucion, ct);

    public void Actualizar(EjecucionProceso ejecucion) =>
        _context.EjecucionesProceso.Update(ejecucion);
}

internal sealed class ResumenAnualRepositorio : IResumenAnualRepositorio
{
    private readonly SicafinDbContext _context;

    public ResumenAnualRepositorio(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<ResumenAnual?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await _context.ResumenesAnuales.FirstOrDefaultAsync(r => r.Id == id, ct);

    public async Task<ResumenAnual?> ObtenerAsync(int anio, string cuentaCodigo, string oficinaCodigo, CancellationToken ct = default)
    {
        var cuenta = (cuentaCodigo ?? string.Empty).Trim();
        var oficina = (oficinaCodigo ?? string.Empty).Trim();
        return await _context.ResumenesAnuales.FirstOrDefaultAsync(
            r => r.Anio == anio && r.CuentaCodigo == cuenta && r.OficinaCodigo == oficina, ct);
    }

    public async Task<IReadOnlyList<ResumenAnual>> ListarPorAnioAsync(int anio, CancellationToken ct = default) =>
        await _context.ResumenesAnuales
            .Where(r => r.Anio == anio)
            .OrderBy(r => r.CuentaCodigo)
            .ToListAsync(ct);

    public async Task AgregarAsync(ResumenAnual resumen, CancellationToken ct = default) =>
        await _context.ResumenesAnuales.AddAsync(resumen, ct);
}
