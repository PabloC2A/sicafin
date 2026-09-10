using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Creditos;

/// <summary>
/// Etiqueta vigente de calificación del crédito (equiv. LoanDelinquencyTag de
/// Fineract, simplificado a grano crédito): peldaño A1–E + días de atraso a
/// la fecha operativa. Se recalcula en el proceso MORA_DIARIA.
/// </summary>
public sealed class EtiquetaMoraCredito : EntidadBase
{
    public Guid CreditoId { get; private set; }
    public string RangoCodigo { get; private set; } = null!;
    public int DiasMora { get; private set; }
    public DateOnly Fecha { get; private set; }

    private EtiquetaMoraCredito() { }

    public static EtiquetaMoraCredito Crear(Guid creditoId, string rangoCodigo, int diasMora, DateOnly fecha)
    {
        if (creditoId == Guid.Empty)
            throw new DomainException("El crédito es obligatorio.");
        if (string.IsNullOrWhiteSpace(rangoCodigo))
            throw new DomainException("El rango de mora es obligatorio.");
        if (diasMora < 0)
            throw new DomainException("Los días de mora no pueden ser negativos.");

        return new EtiquetaMoraCredito
        {
            CreditoId = creditoId,
            RangoCodigo = rangoCodigo.Trim().ToUpperInvariant(),
            DiasMora = diasMora,
            Fecha = fecha
        };
    }

    public void Actualizar(string rangoCodigo, int diasMora, DateOnly fecha)
    {
        if (string.IsNullOrWhiteSpace(rangoCodigo))
            throw new DomainException("El rango de mora es obligatorio.");
        if (diasMora < 0)
            throw new DomainException("Los días de mora no pueden ser negativos.");

        RangoCodigo = rangoCodigo.Trim().ToUpperInvariant();
        DiasMora = diasMora;
        Fecha = fecha;
        ModificadoEn = DateTime.UtcNow;
    }
}
