using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Clientes.Eventos;

public sealed record ClienteRegistrado(Guid ClienteId, string NumeroCliente, Guid SucursalId)
    : IDominioEvento
{
    public Guid Id { get; } = Guid.CreateVersion7();
    public DateTime OcurridoEn { get; } = DateTime.UtcNow;
}
