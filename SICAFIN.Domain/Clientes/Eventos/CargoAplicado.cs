using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Clientes.Eventos;

public sealed record CargoAplicado(Guid CargoClienteId, Guid ClienteId, Guid CargoId, decimal Monto)
    : IDominioEvento
{
    public Guid Id { get; } = Guid.CreateVersion7();
    public DateTime OcurridoEn { get; } = DateTime.UtcNow;
}
