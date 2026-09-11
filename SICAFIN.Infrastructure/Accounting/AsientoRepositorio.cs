using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Accounting;

internal sealed class AsientoRepositorio : RepositorioBase<AsientoContable>, IAsientoRepositorio
{
    public AsientoRepositorio(SicafinDbContext context) : base(context) { }

    public async Task<AsientoContable?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default)
    {
        return await Set.FirstOrDefaultAsync(a => a.Id == id, ct);
    }

    public async Task<AsientoContable?> ObtenerPorNumeroAsync(int numero, CancellationToken ct = default)
    {
        return await Set.FirstOrDefaultAsync(a => a.Numero == numero, ct);
    }

    public new void Actualizar(AsientoContable asiento)
    {
        // Inmutabilidad dura a nivel de persistencia: el dominio ya lo exige,
        // aquí es la red final antes del UPDATE (SEPS: publicado no se edita).
        if (asiento.Estado == EstadoAsiento.Publicado)
            throw new InvalidOperationException(
                $"El asiento {asiento.Numero} está publicado y es inmutable; use un reverso.");
        Set.Update(asiento);
    }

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
        return await Set
            .AnyAsync(a => a.Partidas.Any(p => p.CuentaCodigo == cuentaCodigo), ct);
    }

    public async Task<IReadOnlyList<AsientoContable>> ListarPublicadosAsync(
        DateOnly desde, DateOnly hasta, CancellationToken ct = default)
    {
        return await Set.AsNoTracking()
            .Where(a => a.Estado == EstadoAsiento.Publicado && a.Fecha >= desde && a.Fecha <= hasta)
            .OrderBy(a => a.Fecha)
            .ThenBy(a => a.Numero)
            .ToListAsync(ct);
    }
}
