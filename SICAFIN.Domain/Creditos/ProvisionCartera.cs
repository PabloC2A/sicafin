using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Creditos;

/// <summary>
/// Ajuste diario de la provisión de cartera de un crédito. La base en
/// riesgo × % del peldaño da el monto objetivo del día; el ajuste es la diferencia con la provisión acumulada del crédito
/// (<see cref="Credito.ProvisionAcumulada"/>) y es lo que se asienta: gasto contra acumulada, o al revés si baja.
/// </summary>
public sealed class ProvisionCartera : EntidadBase
{
    public DateOnly Fecha { get; private set; }
    public int Anio { get; private set; }
    public int Mes { get; private set; }
    public Guid CreditoId { get; private set; }
    public string RangoCodigo { get; private set; } = null!;
    public decimal Base { get; private set; }
    public decimal Porcentaje { get; private set; }

    /// <summary>Provisión objetivo del día: base × porcentaje.</summary>
    public decimal Monto { get; private set; }

    /// <summary>Diferencia con la provisión acumulada que se asentó ese día; puede ser negativa.</summary>
    public decimal Ajuste { get; private set; }

    public int? AsientoNumero { get; private set; }

    private ProvisionCartera() { }

    public static ProvisionCartera Crear(
        DateOnly fecha, Guid creditoId, string rangoCodigo, decimal @base, decimal porcentaje, decimal ajuste)
    {
        if (creditoId == Guid.Empty)
            throw new DomainException("El crédito es obligatorio.");
        if (string.IsNullOrWhiteSpace(rangoCodigo))
            throw new DomainException("El rango es obligatorio.");
        if (@base < 0)
            throw new DomainException("La base no puede ser negativa.");
        if (porcentaje < 0 || porcentaje > 100)
            throw new DomainException("El porcentaje debe estar entre 0 y 100.");
        if (ajuste == 0)
            throw new DomainException("Un ajuste de provisión sin diferencia no se registra.");

        return new ProvisionCartera
        {
            Fecha = fecha,
            Anio = fecha.Year,
            Mes = fecha.Month,
            CreditoId = creditoId,
            RangoCodigo = rangoCodigo.Trim().ToUpperInvariant(),
            Base = @base,
            Porcentaje = porcentaje,
            Monto = Redondeo.ADosDecimales(@base * porcentaje / 100m),
            Ajuste = ajuste
        };
    }

    public void MarcarAsiento(int numero)
    {
        if (AsientoNumero.HasValue)
            throw new DomainException("La provisión ya tiene asiento; se reversa, no se re-escribe.");
        if (numero <= 0)
            throw new DomainException("El número de asiento debe ser mayor a cero.");
        AsientoNumero = numero;
        ModificadoEn = DateTime.UtcNow;
    }
}
