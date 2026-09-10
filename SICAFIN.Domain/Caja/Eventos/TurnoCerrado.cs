using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Caja.Eventos;

public sealed record TurnoCerrado(Guid TurnoId, Guid CajaId, Guid PersonalId, decimal Diferencia)
    : IDominioEvento
{
    public Guid Id { get; } = Guid.CreateVersion7();
    public DateTime OcurridoEn { get; } = DateTime.UtcNow;
}
