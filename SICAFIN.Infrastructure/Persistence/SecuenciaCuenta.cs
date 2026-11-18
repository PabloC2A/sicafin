using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Ahorros;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class SecuenciaCuenta(SicafinDbContext context) : ISecuenciaCuenta
{
    public async Task<int> SiguienteAsync(string tipo, Guid sucursalId, CancellationToken ct = default)
    {
        var t = (tipo ?? string.Empty).Trim().ToUpperInvariant();
        var fila = context.SecuenciasCuenta.Local
            .FirstOrDefault(s => s.Tipo == t && s.SucursalId == sucursalId)
            ?? await context.SecuenciasCuenta
                .FirstOrDefaultAsync(s => s.Tipo == t && s.SucursalId == sucursalId, ct);

        if (fila is null)
        {
            fila = new SecuenciaCuentaFila { Tipo = t, SucursalId = sucursalId, Ultimo = 0 };
            await context.SecuenciasCuenta.AddAsync(fila, ct);
        }

        fila.Ultimo++;
        return fila.Ultimo;
    }
}
