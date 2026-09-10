using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Contabilidad.Eventos;

public sealed record AsientoPublicado(Guid AsientoId, int Numero, DateOnly Fecha) : IDominioEvento
{
    public Guid Id { get; } = Guid.CreateVersion7();
    public DateTime OcurridoEn { get; } = DateTime.UtcNow;
}
