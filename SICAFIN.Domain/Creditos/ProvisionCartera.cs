using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Creditos;

/// <summary>
/// Provisión de cartera del mes (equiv. ProvisioningEntry de Fineract,
/// simplificado): base en riesgo × % del peldaño → gasto vs. acumulada.
/// Se reversa al mes siguiente antes de provisionar de nuevo.
/// </summary>
public sealed class ProvisionCartera : EntidadBase
{
    public int Anio { get; private set; }
    public int Mes { get; private set; }
    public Guid CreditoId { get; private set; }
    public string RangoCodigo { get; private set; } = null!;
    public decimal Base { get; private set; }
    public decimal Porcentaje { get; private set; }
    public decimal Monto { get; private set; }
    public int? AsientoNumero { get; private set; }

    private ProvisionCartera() { }

    public static ProvisionCartera Crear(
        int anio, int mes, Guid creditoId, string rangoCodigo, decimal @base, decimal porcentaje)
    {
        if (creditoId == Guid.Empty)
            throw new DomainException("El crédito es obligatorio.");
        if (string.IsNullOrWhiteSpace(rangoCodigo))
            throw new DomainException("El rango es obligatorio.");
        if (@base < 0)
            throw new DomainException("La base no puede ser negativa.");
        if (porcentaje < 0 || porcentaje > 100)
            throw new DomainException("El porcentaje debe estar entre 0 y 100.");

        var monto = Math.Round(@base * porcentaje / 100m, 2, MidpointRounding.AwayFromZero);
        return new ProvisionCartera
        {
            Anio = anio, Mes = mes, CreditoId = creditoId,
            RangoCodigo = rangoCodigo.Trim().ToUpperInvariant(),
            Base = @base, Porcentaje = porcentaje, Monto = monto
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
