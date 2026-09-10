using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Aportes.Eventos;

public sealed record CuentaAporteCerrada(Guid CuentaId, string NumeroCuenta, decimal TotalDevuelto)
    : IDominioEvento
{
    public Guid Id { get; } = Guid.CreateVersion7();
    public DateTime OcurridoEn { get; } = DateTime.UtcNow;
}
