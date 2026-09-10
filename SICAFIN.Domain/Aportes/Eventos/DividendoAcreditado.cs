using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Aportes.Eventos;

public sealed record DividendoAcreditado(Guid CuentaId, string NumeroCuenta, decimal Monto, int Ejercicio)
    : IDominioEvento
{
    public Guid Id { get; } = Guid.CreateVersion7();
    public DateTime OcurridoEn { get; } = DateTime.UtcNow;
}
