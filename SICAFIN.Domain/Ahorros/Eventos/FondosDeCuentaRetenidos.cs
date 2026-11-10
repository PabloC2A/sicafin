using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Ahorros.Eventos;

public sealed record FondosDeCuentaRetenidos(Guid CuentaId, string NumeroCuenta, Guid RetencionId, decimal Monto, bool Gravamen)
    : IDominioEvento
{
    public Guid Id { get; } = Guid.CreateVersion7();
    public DateTime OcurridoEn { get; } = DateTime.UtcNow;
}
