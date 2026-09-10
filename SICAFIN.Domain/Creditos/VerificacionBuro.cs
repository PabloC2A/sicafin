using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Creditos;

/// <summary>
/// Verificación en central/buró (equiv. CreditCheck): score + respuesta JSON
/// cruda + regla (score &lt; mínimo exige garante o doble aprobación).
/// Gateway real va por ServicioExterno; aquí solo la decisión trazable.
/// </summary>
public sealed class VerificacionBuro : EntidadBase
{
    public Guid CreditoId { get; private set; }
    public string Fuente { get; private set; } = null!;
    public int? Score { get; private set; }
    public DateOnly Fecha { get; private set; }
    public string? RespuestaJson { get; private set; }
    public bool ExigeGaranteAdicional { get; private set; }

    private VerificacionBuro() { }

    public static VerificacionBuro Registrar(
        Guid creditoId, string fuente, int? score, DateOnly fecha, string? respuestaJson, int scoreMinimo)
    {
        if (creditoId == Guid.Empty)
            throw new DomainException("El crédito es obligatorio.");
        if (string.IsNullOrWhiteSpace(fuente))
            throw new DomainException("La fuente es obligatoria.");
        if (score.HasValue && (score.Value < 0 || score.Value > 1000))
            throw new DomainException("El score no es válido.");

        return new VerificacionBuro
        {
            CreditoId = creditoId,
            Fuente = fuente.Trim().ToUpperInvariant(),
            Score = score,
            Fecha = fecha,
            RespuestaJson = string.IsNullOrWhiteSpace(respuestaJson) ? null : respuestaJson.Trim(),
            ExigeGaranteAdicional = score.HasValue && score.Value < scoreMinimo
        };
    }
}
