using SICAFIN.Dominio.Comun;



namespace SICAFIN.Dominio.Credito;

/// <summary>Decisiones permitidas por <c>cre_aprobacion_credito.decision</c> (<c>SCRUM-70 / CU-D5.4</c>).</summary>
public enum DecisionVotoComite
{
    /// <summary>Voto favorable a la aprobación de la solicitud.</summary>
    Aprueba,

    /// <summary>Voto desfavorable que niega la solicitud.</summary>
    Niega,

    /// <summary>Voto favorable sujeto a condiciones registradas por el comité.</summary>
    Condiciona,
}

/// <summary>
/// Voto individual emitido por un dignatario del órgano competente sobre una solicitud de crédito
/// (<c>cre_aprobacion_credito</c>; <c>SCRUM-70 / CU-D5.4</c>). Un vocal con conflicto de interés no vota.
/// </summary>
public sealed class AprobacionCredito
{
    private AprobacionCredito(
        Guid aprobacionCreditoId,
        Guid solicitudId,
        Guid nivelId,
        Guid dignatarioId,
        DecisionVotoComite decision,
        Guid? resolucionId,
        DateTimeOffset fechaUtc,
        bool conflictoInteres)
    {
        AprobacionCreditoId = aprobacionCreditoId;
        SolicitudId = solicitudId;
        NivelId = nivelId;
        DignatarioId = dignatarioId;
        Decision = decision;
        ResolucionId = resolucionId;
        FechaUtc = fechaUtc;
        ConflictoInteres = conflictoInteres;
    }

    /// <summary>Identificador único del voto (<c>cre_aprobacion_credito.aprobacion_credito_id</c>).</summary>
    public Guid AprobacionCreditoId { get; }

    /// <summary>Identificador de la solicitud de crédito votada.</summary>
    public Guid SolicitudId { get; }

    /// <summary>Identificador del nivel de aprobación del manual de crédito.</summary>
    public Guid NivelId { get; }

    /// <summary>Identificador del dignatario votante (<c>gob_dignatario.dignatario_id</c>).</summary>
    public Guid DignatarioId { get; }

    /// <summary>Decisión emitida por el vocal.</summary>
    public DecisionVotoComite Decision { get; }

    /// <summary>Resolución de órgano en la que se adopta la decisión.</summary>
    public Guid? ResolucionId { get; }

    /// <summary>Fecha y hora UTC en la que se registró el voto.</summary>
    public DateTimeOffset FechaUtc { get; }

    /// <summary>Indica si existió conflicto de interés (siempre <c>false</c> en votos válidos).</summary>
    public bool ConflictoInteres { get; }

    /// <summary>Indica si el voto cuenta como favorable para alcanzar las firmas requeridas.</summary>
    public bool EsFavorable => Decision is DecisionVotoComite.Aprueba or DecisionVotoComite.Condiciona;

    /// <summary>Crea y valida el registro de un voto de comité rechazando conflictos de interés.</summary>
    public static Resultado<AprobacionCredito> Crear(
        Guid aprobacionCreditoId,
        Guid solicitudId,
        Guid nivelId,
        Guid dignatarioId,
        DecisionVotoComite decision,
        DateTimeOffset fechaUtc,
        bool conflictoInteres,
        Guid? resolucionId = null)
    {
        if (aprobacionCreditoId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-APROBACION-ID", "El identificador del voto de aprobación es obligatorio.");
        }

        if (solicitudId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-SOLICITUD-ID", "El identificador de la solicitud de crédito es obligatorio.");
        }

        if (nivelId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-NIVEL-ID", "El identificador del nivel de aprobación es obligatorio.");
        }

        if (dignatarioId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-DIGNATARIO-ID", "El identificador del dignatario votante es obligatorio.");
        }

        if (!Enum.IsDefined(decision))
        {
            return Error.Funcional("E-CRE-DECISION-VOTO", "La decisión del voto debe ser APRUEBA, NIEGA o CONDICIONA.");
        }

        if (fechaUtc == default)
        {
            return Error.Funcional("E-CRE-FECHA-VOTO", "La fecha y hora UTC del voto son obligatorias.");
        }

        if (resolucionId is { } idRes && idRes == Guid.Empty)
        {
            return Error.Funcional("E-GOB-RESOLUCION-ID", "El identificador de la resolución de órgano no es válido.");
        }

        if (conflictoInteres)
        {
            return Error.Funcional(
                "E-CRE-CONFLICTO-INTERES",
                "Un vocal con conflicto de interés no puede votar sobre esta solicitud de crédito.");
        }

        return new AprobacionCredito(
            aprobacionCreditoId,
            solicitudId,
            nivelId,
            dignatarioId,
            decision,
            resolucionId,
            fechaUtc.ToUniversalTime(),
            conflictoInteres: false);
    }

    /// <summary>Reconstruye un voto persistido en <c>cre_aprobacion_credito</c>.</summary>
    public static AprobacionCredito Reconstruir(
        Guid aprobacionCreditoId,
        Guid solicitudId,
        Guid nivelId,
        Guid dignatarioId,
        DecisionVotoComite decision,
        Guid? resolucionId,
        DateTimeOffset fechaUtc,
        bool conflictoInteres) =>
        new(
            aprobacionCreditoId,
            solicitudId,
            nivelId,
            dignatarioId,
            decision,
            resolucionId,
            fechaUtc.ToUniversalTime(),
            conflictoInteres);

    /// <summary>Devuelve el literal canónico persistido en <c>cre_aprobacion_credito.decision</c>.</summary>
    public string DecisionComoTexto() => DecisionComoTexto(Decision);

    /// <summary>Devuelve el literal canónico persistido en <c>cre_aprobacion_credito.decision</c>.</summary>
    public static string DecisionComoTexto(DecisionVotoComite decision) => decision switch
    {
        DecisionVotoComite.Aprueba => "APRUEBA",
        DecisionVotoComite.Niega => "NIEGA",
        DecisionVotoComite.Condiciona => "CONDICIONA",
        _ => throw new InvalidOperationException("Decisión de voto de comité no soportada."),
    };

    /// <summary>Convierte un texto hacia <see cref="DecisionVotoComite"/> sin lanzar excepciones.</summary>
    public static Resultado<DecisionVotoComite> ParsearDecision(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "APRUEBA" => DecisionVotoComite.Aprueba,
            "NIEGA" => DecisionVotoComite.Niega,
            "CONDICIONA" => DecisionVotoComite.Condiciona,
            _ => Error.Funcional(
                "E-CRE-DECISION-VOTO",
                "La decisión del voto debe ser APRUEBA, NIEGA o CONDICIONA."),
        };
}

/// <summary>
/// Excepción justificada de política de crédito aceptada por el comité
/// (<c>cre_excepcion_credito</c>; <c>SCRUM-70 / CU-D5.4 CA-3</c>).
/// </summary>
public sealed class ExcepcionCredito
{
    /// <summary>Longitud máxima de la política exceptuada y de su justificación.</summary>
    public const int LongitudMaximaTexto = 2000;

    /// <summary>Política por defecto cuando el comité acepta una excepción por sobreendeudamiento.</summary>
    public const string PoliticaSobreendeudamiento = "SOBREENDEUDAMIENTO";

    private ExcepcionCredito(
        Guid excepcionId,
        Guid solicitudId,
        string politicaExceptuada,
        string justificacion,
        Guid aprobadoPor,
        Guid? resolucionId)
    {
        ExcepcionId = excepcionId;
        SolicitudId = solicitudId;
        PoliticaExceptuada = politicaExceptuada;
        Justificacion = justificacion;
        AprobadoPor = aprobadoPor;
        ResolucionId = resolucionId;
    }

    /// <summary>Identificador único de la excepción (<c>cre_excepcion_credito.excepcion_id</c>).</summary>
    public Guid ExcepcionId { get; }

    /// <summary>Identificador de la solicitud de crédito exceptuada.</summary>
    public Guid SolicitudId { get; }

    /// <summary>Nombre o código de la política de crédito exceptuada.</summary>
    public string PoliticaExceptuada { get; }

    /// <summary>Justificación formal registrada por el comité para aceptar la excepción.</summary>
    public string Justificacion { get; }

    /// <summary>Usuario actor de la sesión que registra la aprobación de la excepción (<c>E-SEG-001</c>).</summary>
    public Guid AprobadoPor { get; }

    /// <summary>Resolución de órgano que respalda la excepción.</summary>
    public Guid? ResolucionId { get; }

    /// <summary>Crea y valida una excepción de política de crédito con justificación obligatoria.</summary>
    public static Resultado<ExcepcionCredito> Crear(
        Guid excepcionId,
        Guid solicitudId,
        string politicaExceptuada,
        string justificacion,
        Guid aprobadoPor,
        Guid? resolucionId = null)
    {
        if (excepcionId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-EXCEPCION-ID", "El identificador de la excepción de crédito es obligatorio.");
        }

        if (solicitudId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-SOLICITUD-ID", "El identificador de la solicitud de crédito es obligatorio.");
        }

        if (aprobadoPor == Guid.Empty)
        {
            return Error.Funcional("E-SEG-SESION", "El usuario que registra la excepción de crédito es obligatorio.");
        }

        var politicaLimpia = politicaExceptuada?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(politicaLimpia) || politicaLimpia.Length > LongitudMaximaTexto)
        {
            return Error.Funcional(
                "E-CRE-EXCEPCION-POLITICA",
                $"La política exceptuada es obligatoria y no debe superar los {LongitudMaximaTexto} caracteres.");
        }

        var justificacionLimpia = justificacion?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(justificacionLimpia) || justificacionLimpia.Length > LongitudMaximaTexto)
        {
            return Error.Funcional(
                "E-CRE-EXCEPCION-JUSTIFICACION",
                $"La justificación de la excepción es obligatoria y no debe superar los {LongitudMaximaTexto} caracteres.");
        }

        if (resolucionId is { } idRes && idRes == Guid.Empty)
        {
            return Error.Funcional("E-GOB-RESOLUCION-ID", "El identificador de la resolución de órgano no es válido.");
        }

        return new ExcepcionCredito(
            excepcionId,
            solicitudId,
            politicaLimpia,
            justificacionLimpia,
            aprobadoPor,
            resolucionId);
    }

    /// <summary>Reconstruye una excepción persistida en <c>cre_excepcion_credito</c>.</summary>
    public static ExcepcionCredito Reconstruir(
        Guid excepcionId,
        Guid solicitudId,
        string politicaExceptuada,
        string justificacion,
        Guid aprobadoPor,
        Guid? resolucionId) =>
        new(
            excepcionId,
            solicitudId,
            politicaExceptuada,
            justificacion,
            aprobadoPor,
            resolucionId);
}
