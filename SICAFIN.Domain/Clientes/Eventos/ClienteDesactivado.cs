using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Clientes.Eventos;

public sealed record ClienteDesactivado(Guid ClienteId, string NumeroCliente, string UsuarioId)
    : IDominioEvento
{
    public Guid Id { get; } = Guid.CreateVersion7();
    public DateTime OcurridoEn { get; } = DateTime.UtcNow;
}
