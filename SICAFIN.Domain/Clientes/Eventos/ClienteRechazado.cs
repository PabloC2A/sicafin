using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Clientes.Eventos;

public sealed record ClienteRechazado(Guid ClienteId, string NumeroCliente, string RechazadoPorUsuarioId, string? Motivo)
    : IDominioEvento
{
    public Guid Id { get; } = Guid.CreateVersion7();
    public DateTime OcurridoEn { get; } = DateTime.UtcNow;
}
