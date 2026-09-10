using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Clientes.Eventos;

public sealed record CargoExonerado(Guid CargoClienteId, Guid ClienteId, decimal Monto, string Motivo)
    : IDominioEvento
{
    public Guid Id { get; } = Guid.CreateVersion7();
    public DateTime OcurridoEn { get; } = DateTime.UtcNow;
}
