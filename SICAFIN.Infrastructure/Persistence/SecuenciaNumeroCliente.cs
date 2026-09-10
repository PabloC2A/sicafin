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
public sealed class SecuenciaNumeroCliente : ISecuenciaNumeroCliente
{
    private readonly SicafinDbContext _context;

    public SecuenciaNumeroCliente(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<int> SiguienteAsync(Guid sucursalId, CancellationToken ct = default)
    {
        var fila = await _context.SecuenciasCliente
            .FirstOrDefaultAsync(s => s.SucursalId == sucursalId, ct);

        if (fila is null)
        {
            fila = new SecuenciaCliente(sucursalId);
            await _context.SecuenciasCliente.AddAsync(fila, ct);
        }

        return fila.Avanzar();
    }
}
