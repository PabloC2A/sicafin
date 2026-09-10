using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Creditos.Eventos;

public sealed record CreditoDesembolsado(Guid CreditoId, string NumeroCredito, decimal Monto)
    : IDominioEvento
{
    public Guid Id { get; } = Guid.CreateVersion7();
    public DateTime OcurridoEn { get; } = DateTime.UtcNow;
}
