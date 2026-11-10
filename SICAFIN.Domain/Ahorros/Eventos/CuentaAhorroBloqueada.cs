using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Ahorros.Eventos;

public sealed record CuentaAhorroBloqueada(Guid CuentaId, string NumeroCuenta, AlcanceDeBloqueo Alcance, string Motivo)
    : IDominioEvento
{
    public Guid Id { get; } = Guid.CreateVersion7();
    public DateTime OcurridoEn { get; } = DateTime.UtcNow;
}
