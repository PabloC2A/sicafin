using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Creditos.Eventos;

public sealed record ReestructuraSolicitada(Guid SolicitudId, Guid CreditoId, string Motivo)
    : IDominioEvento
{
    public Guid Id { get; } = Guid.CreateVersion7();
    public DateTime OcurridoEn { get; } = DateTime.UtcNow;
}
