using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Infrastructure.Persistence;

/// <summary>
/// Secuencia persistente por sucursal. No llama a SaveChanges: el incremento
/// queda en el ChangeTracker y se confirma junto con el cliente en la misma
/// transacción de la unidad de trabajo. En SQLite los escritores se
/// serializan con bloqueo a nivel de BD, por lo que dos altas concurrentes
/// no obtienen el mismo número; el índice UNIQUE de NumeroCliente es la
/// red de seguridad final.
/// </summary>
public sealed class SecuenciaNumeroCliente(SicafinDbContext context) : ISecuenciaNumeroCliente
{
    public async Task<int> SiguienteAsync(Guid sucursalId, CancellationToken ct = default)
    {
        var fila = context.SecuenciasCliente.Local
            .FirstOrDefault(s => s.SucursalId == sucursalId)
            ?? await context.SecuenciasCliente
                .FirstOrDefaultAsync(s => s.SucursalId == sucursalId, ct);

        if (fila is null)
        {
            fila = new SecuenciaCliente(sucursalId);
            await context.SecuenciasCliente.AddAsync(fila, ct);
        }

        return fila.Avanzar();
    }
}
