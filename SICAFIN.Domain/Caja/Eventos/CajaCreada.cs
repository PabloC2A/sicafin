using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Caja.Eventos;

public sealed record CajaCreada(Guid CajaId, string Nombre, Guid SucursalId)
    : IDominioEvento
{
    public Guid Id { get; } = Guid.CreateVersion7();
    public DateTime OcurridoEn { get; } = DateTime.UtcNow;
}
