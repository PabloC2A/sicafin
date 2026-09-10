using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Creditos;

/// <summary>
/// Pausa justificada de mora (equiv. DelinquencyPausePeriod): demanda,
/// calamidad o arreglo formal. Mientras cubre la fecha operativa, el proceso
/// MORA_DIARIA no sube el peldaño.
/// </summary>
public sealed class PausaMora : EntidadBase
{
    public Guid CreditoId { get; private set; }
    public DateOnly Desde { get; private set; }
    public DateOnly Hasta { get; private set; }
    public string Motivo { get; private set; } = null!;

    private PausaMora() { }

    public static PausaMora Crear(Guid creditoId, DateOnly desde, DateOnly hasta, string motivo)
    {
        if (creditoId == Guid.Empty)
            throw new DomainException("El crédito es obligatorio.");
        if (hasta < desde)
            throw new DomainException("La fecha fin no puede ser anterior al inicio.");
        if (string.IsNullOrWhiteSpace(motivo))
            throw new DomainException("El motivo de la pausa es obligatorio.");

        return new PausaMora
        {
            CreditoId = creditoId,
            Desde = desde,
            Hasta = hasta,
            Motivo = motivo.Trim()
        };
    }

    public bool Cubre(DateOnly fecha) => fecha >= Desde && fecha <= Hasta;
}
