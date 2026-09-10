using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Ahorros;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class SecuenciaCuenta : ISecuenciaCuenta
{
    private readonly SicafinDbContext _context;

    public SecuenciaCuenta(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<int> SiguienteAsync(string tipo, Guid sucursalId, CancellationToken ct = default)
    {
        var t = (tipo ?? string.Empty).Trim().ToUpperInvariant();
        var fila = await _context.SecuenciasCuenta
            .FirstOrDefaultAsync(s => s.Tipo == t && s.SucursalId == sucursalId, ct);

        if (fila is null)
        {
            fila = new SecuenciaCuentaFila { Tipo = t, SucursalId = sucursalId, Ultimo = 0 };
            await _context.SecuenciasCuenta.AddAsync(fila, ct);
        }

        fila.Ultimo++;
        return fila.Ultimo;
    }
}
