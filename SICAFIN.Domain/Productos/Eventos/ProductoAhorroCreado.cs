using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Productos.Eventos;

public sealed record ProductoAhorroCreado(Guid ProductoId, string Nombre, TipoProductoAhorro Tipo)
    : IDominioEvento
{
    public Guid Id { get; } = Guid.CreateVersion7();
    public DateTime OcurridoEn { get; } = DateTime.UtcNow;
}
