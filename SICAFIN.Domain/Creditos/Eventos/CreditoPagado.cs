using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Creditos.Eventos;

public sealed record CreditoPagado(Guid CreditoId, string NumeroCredito)
    : IDominioEvento
{
    public Guid Id { get; } = Guid.CreateVersion7();
    public DateTime OcurridoEn { get; } = DateTime.UtcNow;
}
