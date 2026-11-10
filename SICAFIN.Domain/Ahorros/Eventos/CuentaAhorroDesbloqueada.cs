using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Ahorros.Eventos;

public sealed record CuentaAhorroDesbloqueada(Guid CuentaId, string NumeroCuenta, AlcanceDeBloqueo Alcance)
    : IDominioEvento
{
    public Guid Id { get; } = Guid.CreateVersion7();
    public DateTime OcurridoEn { get; } = DateTime.UtcNow;
}
