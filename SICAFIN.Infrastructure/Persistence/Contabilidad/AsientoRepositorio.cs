using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Infrastructure.Persistence.Contabilidad;

internal sealed class AsientoRepositorio(SicafinDbContext context)
    : RepositorioBase<AsientoContable>(context), IAsientoRepositorio
{
    public async Task<AsientoContable?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await Set.Include(a => a.Partidas).FirstOrDefaultAsync(a => a.Id == id, ct);

    public async Task<AsientoContable?> ObtenerPorNumeroAsync(int numero, CancellationToken ct = default) =>
        await Set.Include(a => a.Partidas).FirstOrDefaultAsync(a => a.Numero == numero, ct);

    public async Task<int> SiguienteNumeroAsync(CancellationToken ct = default)
    {
        var fila = await Contexto.SecuenciasAsiento.FirstOrDefaultAsync(ct);
        if (fila is null)
        {
            fila = new SecuenciaAsiento(1);
            await Contexto.SecuenciasAsiento.AddAsync(fila, ct);
        }

        return fila.Avanzar();
    }

    public async Task<bool> TieneMovimientosAsync(string cuentaCodigo, CancellationToken ct = default)
    {
        cuentaCodigo = CuentaContable.Normalizar(cuentaCodigo);
        return await Set.AnyAsync(a => a.Partidas.Any(p => p.CuentaCodigo == cuentaCodigo), ct);
    }

    public async Task<IReadOnlyList<AsientoContable>> ListarPublicadosAsync(
        DateOnly desde, DateOnly hasta, CancellationToken ct = default)
    {
        return await Set.AsNoTracking()
            .Include(a => a.Partidas)
            .Where(a => a.Estado == EstadoAsiento.Publicado && a.Fecha >= desde && a.Fecha <= hasta)
            .OrderBy(a => a.Fecha)
            .ThenBy(a => a.Numero)
            .ToListAsync(ct);
    }
}
