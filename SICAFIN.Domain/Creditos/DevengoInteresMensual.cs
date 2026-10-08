using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Creditos;

/// <summary>
/// Interés devengado del mes por crédito (equiv. INTERESDEV del legacy:
/// una fila por crédito × mes con el interés de las cuotas vencidas ese mes).
/// Solo-inserción mensual; la contabilización del devengo es fase 2
/// (equiv. transacciones ACCRUAL de Fineract).
/// </summary>
public sealed class DevengoInteresMensual : EntidadBase
{
    public Guid CreditoId { get; private set; }
    public int Anio { get; private set; }
    public int Mes { get; private set; }
    public decimal Monto { get; private set; }

    private DevengoInteresMensual() { }

    public static DevengoInteresMensual Crear(Guid creditoId, int anio, int mes, decimal monto)
    {
        if (creditoId == Guid.Empty)
            throw new DomainException("El crédito es obligatorio.");
        if (anio < 2000 || anio > 2100)
            throw new DomainException("El año del devengo no es válido.");
        if (mes is < 1 or > 12)
            throw new DomainException("El mes del devengo no es válido.");
        if (monto < 0)
            throw new DomainException("El monto devengado no puede ser negativo.");
        if (Math.Round(monto, 2) != monto)
            throw new DomainException("El monto admite máximo 2 decimales (USD).");

        return new DevengoInteresMensual { CreditoId = creditoId, Anio = anio, Mes = mes, Monto = monto };
    }
}
