using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Productos.Eventos;

public sealed record ProductoCreditoCreado(Guid ProductoId, string Nombre)
    : IDominioEvento
{
    public Guid Id { get; } = Guid.CreateVersion7();
    public DateTime OcurridoEn { get; } = DateTime.UtcNow;
}
