using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Caja.Eventos;

public sealed record CajaReactivada(Guid CajaId, string Nombre) : IDominioEvento
{
    public Guid Id { get; } = Guid.CreateVersion7();
    public DateTime OcurridoEn { get; } = DateTime.UtcNow;
}
