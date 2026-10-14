using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Ahorros.Eventos;

public sealed record FondosDeCuentaLiberados(Guid CuentaId, string NumeroCuenta, Guid RetencionId, decimal Monto)
    : IDominioEvento
{
    public Guid Id { get; } = Guid.CreateVersion7();
    public DateTime OcurridoEn { get; } = DateTime.UtcNow;
}
