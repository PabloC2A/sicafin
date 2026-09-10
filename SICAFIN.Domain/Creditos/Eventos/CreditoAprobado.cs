using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Creditos.Eventos;

public sealed record CreditoAprobado(Guid CreditoId, string NumeroCredito, decimal MontoAprobado)
    : IDominioEvento
{
    public Guid Id { get; } = Guid.CreateVersion7();
    public DateTime OcurridoEn { get; } = DateTime.UtcNow;
}
