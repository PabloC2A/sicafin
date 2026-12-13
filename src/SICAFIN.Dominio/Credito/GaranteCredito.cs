using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.Credito;

/// <summary>
/// Garante solidario vinculado al crédito concedido (<c>cre_garante_credito</c>).
/// </summary>
public sealed class GaranteCredito
{
    private const long PorcentajeMaximoMillonesimas = 1_000_000L;

    private GaranteCredito(
        Guid garanteId,
        Guid creditoId,
        Guid socioGaranteId,
        Tasa pctBloqueo)
    {
        GaranteId = garanteId;
        CreditoId = creditoId;
        SocioGaranteId = socioGaranteId;
        PctBloqueo = pctBloqueo;
    }

    public Guid GaranteId { get; }
    public Guid CreditoId { get; }
    public Guid SocioGaranteId { get; }
    public Tasa PctBloqueo { get; }

    /// <summary>Crea y valida la vinculación de un socio garante al crédito.</summary>
    public static Resultado<GaranteCredito> Crear(
        Guid garanteId,
        Guid creditoId,
        Guid socioGaranteId,
        Guid socioDeudorId,
        Tasa pctBloqueo)
    {
        if (garanteId == Guid.Empty || creditoId == Guid.Empty || socioGaranteId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-GARANTE-ID", "Los identificadores del garante y crédito son obligatorios.");
        }

        if (socioGaranteId == socioDeudorId)
        {
            return Error.Funcional(
                "E-CRE-GARANTE-PROPIO",
                "El socio solicitante no puede ser garante de su propia operación de crédito.");
        }

        if (pctBloqueo.Millonesimas < 0 || pctBloqueo.Millonesimas > PorcentajeMaximoMillonesimas)
        {
            return Error.Funcional(
                "E-CRE-GARANTE-BLOQUEO",
                "El porcentaje de bloqueo del garante debe estar entre 0 % y 100 %.");
        }

        return new GaranteCredito(garanteId, creditoId, socioGaranteId, pctBloqueo);
    }

    /// <summary>Reconstruye un garante desde almacenamiento confiable.</summary>
    public static GaranteCredito Reconstruir(
        Guid garanteId,
        Guid creditoId,
        Guid socioGaranteId,
        Tasa pctBloqueo) =>
        new(garanteId, creditoId, socioGaranteId, pctBloqueo);
}

/// <summary>Datos de entrada de dominio para asociar un garante al conceder crédito.</summary>
public sealed record DatosGaranteConcesion(Guid SocioGaranteId, Tasa PctBloqueo);
