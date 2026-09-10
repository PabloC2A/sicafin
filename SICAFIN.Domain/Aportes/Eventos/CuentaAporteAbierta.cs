using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Aportes.Eventos;

public sealed record CuentaAporteAbierta(Guid CuentaId, string NumeroCuenta, Guid ClienteId)
    : IDominioEvento
{
    public Guid Id { get; } = Guid.CreateVersion7();
    public DateTime OcurridoEn { get; } = DateTime.UtcNow;
}
