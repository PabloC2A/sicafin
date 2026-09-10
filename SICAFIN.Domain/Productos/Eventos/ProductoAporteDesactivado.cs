using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Productos.Eventos;

public sealed record ProductoAporteDesactivado(Guid ProductoId, string Nombre, string? Motivo)
    : IDominioEvento
{
    public Guid Id { get; } = Guid.CreateVersion7();
    public DateTime OcurridoEn { get; } = DateTime.UtcNow;
}
