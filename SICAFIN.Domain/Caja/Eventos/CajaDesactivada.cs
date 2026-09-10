using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Caja.Eventos;

public sealed record CajaDesactivada(Guid CajaId, string Nombre, string? Motivo)
    : IDominioEvento
{
    public Guid Id { get; } = Guid.CreateVersion7();
    public DateTime OcurridoEn { get; } = DateTime.UtcNow;
}
