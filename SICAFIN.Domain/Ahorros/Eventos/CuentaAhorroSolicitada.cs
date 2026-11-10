using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Ahorros.Eventos;

public sealed record CuentaAhorroSolicitada(Guid CuentaId, string NumeroCuenta, Guid ClienteId)
    : IDominioEvento
{
    public Guid Id { get; } = Guid.CreateVersion7();
    public DateTime OcurridoEn { get; } = DateTime.UtcNow;
}
