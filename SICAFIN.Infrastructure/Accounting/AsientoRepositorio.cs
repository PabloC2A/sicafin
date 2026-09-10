using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Accounting;

internal sealed class AsientoRepositorio : IAsientoRepositorio
{
    private readonly SicafinDbContext _context;

    public AsientoRepositorio(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<AsientoContable?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default)
    {
        return await _context.AsientosContables.FirstOrDefaultAsync(a => a.Id == id, ct);
    }

    public async Task<AsientoContable?> ObtenerPorNumeroAsync(int numero, CancellationToken ct = default)
    {
        return await _context.AsientosContables.FirstOrDefaultAsync(a => a.Numero == numero, ct);
    }

    public async Task AgregarAsync(AsientoContable asiento, CancellationToken ct = default)
    {
        await _context.AsientosContables.AddAsync(asiento, ct);
    }

    public void Actualizar(AsientoContable asiento)
    {
        // Inmutabilidad dura a nivel de persistencia: el dominio ya lo exige,
        // aquí es la red final antes del UPDATE (SEPS: publicado no se edita).
        if (asiento.Estado == EstadoAsiento.Publicado)
            throw new InvalidOperationException(
                $"El asiento {asiento.Numero} está publicado y es inmutable; use un reverso.");
        _context.AsientosContables.Update(asiento);
    }

    public async Task<int> SiguienteNumeroAsync(CancellationToken ct = default)
    {
        var fila = await _context.SecuenciasAsiento.FirstOrDefaultAsync(ct);
        if (fila is null)
        {
            fila = new SecuenciaAsiento(1);
            await _context.SecuenciasAsiento.AddAsync(fila, ct);
        }

        return fila.Avanzar();
    }

    public async Task<bool> TieneMovimientosAsync(string cuentaCodigo, CancellationToken ct = default)
    {
        cuentaCodigo = CuentaContable.Normalizar(cuentaCodigo);
        return await _context.AsientosContables
            .AnyAsync(a => a.Partidas.Any(p => p.CuentaCodigo == cuentaCodigo), ct);
    }

    public async Task<IReadOnlyList<AsientoContable>> ListarPublicadosAsync(
        DateOnly desde, DateOnly hasta, CancellationToken ct = default)
    {
        return await _context.AsientosContables
            .Where(a => a.Estado == EstadoAsiento.Publicado && a.Fecha >= desde && a.Fecha <= hasta)
            .OrderBy(a => a.Fecha)
            .ThenBy(a => a.Numero)
            .ToListAsync(ct);
    }
}
