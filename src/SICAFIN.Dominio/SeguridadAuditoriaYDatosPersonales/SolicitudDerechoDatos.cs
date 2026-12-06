using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;

/// <summary>Derechos del titular reconocidos en la LOPDP Arts. 13–19 (<c>aud_solicitud_derecho_datos.derecho</c>).</summary>
public enum DerechoTitular
{
    /// <summary>Derecho de acceso a datos personales (LOPDP Art. 13).</summary>
    Acceso,

    /// <summary>Derecho de rectificación y actualización (LOPDP Art. 14).</summary>
    Rectificacion,

    /// <summary>Derecho de eliminación o supresión (LOPDP Art. 15, sujeto a RGLOPDP Art. 9).</summary>
    Eliminacion,

    /// <summary>Derecho de oposición al tratamiento (LOPDP Art. 16).</summary>
    Oposicion,

    /// <summary>Derecho a la portabilidad estructurada (LOPDP Arts. 17–18, SPDP-SPD-2025-0030-R Art. 22).</summary>
    Portabilidad,

    /// <summary>Derecho de suspensión o revocatoria del tratamiento (LOPDP Art. 19, SPDP-SPD-2025-0030-R Arts. 16 y 18).</summary>
    Suspension,

    /// <summary>Derecho a no ser objeto de decisiones basadas únicamente en valoraciones automatizadas (LOPDP Art. 20).</summary>
    NoDecisionAutomatizada,
}

/// <summary>Resultado final de atención de una solicitud (<c>aud_solicitud_derecho_datos.resultado</c>).</summary>
public enum ResultadoSolicitudDerecho
{
    /// <summary>Solicitud atendida favorablemente o ejecutada conforme a la LOPDP.</summary>
    Atendida,

    /// <summary>Solicitud negada motivadamente por excepción legal o conservación documental obligatoria.</summary>
    Negada,
}

/// <summary>Formatos estructurados soportados para la exportación de portabilidad (LOPDP Art. 17, CA-6).</summary>
public enum FormatoExportacionPortabilidad
{
    /// <summary>Archivo de valores separados por coma (RFC 4180, UTF-8).</summary>
    Csv,

    /// <summary>Documento JSON estructurado (UTF-8).</summary>
    Json,
}

/// <summary>
/// Raíz de agregado de la solicitud de ejercicio de derechos del titular LOPDP
/// (<c>aud_solicitud_derecho_datos</c>; <c>CU-D13.7</c>, <c>SCRUM-110</c>).
/// </summary>
public sealed class SolicitudDerechoDatos
{
    /// <summary>Código del parámetro normativo para suspensión o revocatoria (3 días término).</summary>
    public const string CodigoParametroPlazoSuspension = "PLAZO_SUSPENSION_DATOS";

    /// <summary>Código del parámetro normativo general para derechos ARCO+ (15 días).</summary>
    public const string CodigoParametroPlazoDerechos = "PLAZO_DERECHOS_TITULAR";

    /// <summary>Plazo mínimo legal de conservación documental física en años (RGLOPDP Art. 9 / SEPS-2025-0174 Art. 53).</summary>
    public const int AniosConservacionFisica = 10;

    /// <summary>Plazo mínimo legal de conservación documental digital en años (RGLOPDP Art. 9 / SEPS-2025-0174 Art. 53).</summary>
    public const int AniosConservacionDigital = 15;

    /// <summary>Longitud máxima del motivo o sustento registrado en bitácora.</summary>
    public const int LongitudMaximaMotivo = 2000;

    private SolicitudDerechoDatos(
        Guid solicitudDerechoId,
        Guid socioId,
        DerechoTitular derecho,
        DateTimeOffset recibidaUtc,
        DateOnly fechaLimite,
        DateTimeOffset? respondidaUtc,
        ResultadoSolicitudDerecho? resultado)
    {
        SolicitudDerechoId = solicitudDerechoId;
        SocioId = socioId;
        Derecho = derecho;
        RecibidaUtc = recibidaUtc;
        FechaLimite = fechaLimite;
        RespondidaUtc = respondidaUtc;
        Resultado = resultado;
    }

    /// <summary>Identificador único de la solicitud (<c>aud_solicitud_derecho_datos.solicitud_derecho_id</c>).</summary>
    public Guid SolicitudDerechoId { get; }

    /// <summary>Socio titular solicitante (<c>aud_solicitud_derecho_datos.socio_id</c>).</summary>
    public Guid SocioId { get; }

    /// <summary>Derecho LOPDP ejercido.</summary>
    public DerechoTitular Derecho { get; }

    /// <summary>Fecha y hora UTC de recepción de la solicitud.</summary>
    public DateTimeOffset RecibidaUtc { get; }

    /// <summary>Fecha límite legal calculada con el parámetro normativo vigente a la fecha de recepción.</summary>
    public DateOnly FechaLimite { get; }

    /// <summary>Fecha y hora UTC de respuesta registrada, o <c>null</c> mientras sigue pendiente.</summary>
    public DateTimeOffset? RespondidaUtc { get; private set; }

    /// <summary>Resultado definitivo registrado al responder, o <c>null</c> mientras sigue pendiente.</summary>
    public ResultadoSolicitudDerecho? Resultado { get; private set; }

    /// <summary>Indica si la solicitud ya recibió respuesta definitiva.</summary>
    public bool EstaRespondida => RespondidaUtc.HasValue;

    /// <summary>Indica el código del parámetro normativo aplicable según el derecho solicitado (CA-2).</summary>
    public static string ObtenerCodigoParametroPlazo(DerechoTitular derecho) =>
        derecho == DerechoTitular.Suspension
            ? CodigoParametroPlazoSuspension
            : CodigoParametroPlazoDerechos;

    /// <summary>Convierte el texto del derecho al enumerado de dominio.</summary>
    public static Resultado<DerechoTitular> ParsearDerecho(string? derechoTexto)
    {
        var limpio = derechoTexto?.Trim().ToUpperInvariant() ?? string.Empty;
        return limpio switch
        {
            "ACCESO" => DerechoTitular.Acceso,
            "RECTIFICACION" => DerechoTitular.Rectificacion,
            "ELIMINACION" => DerechoTitular.Eliminacion,
            "OPOSICION" => DerechoTitular.Oposicion,
            "PORTABILIDAD" => DerechoTitular.Portabilidad,
            "SUSPENSION" => DerechoTitular.Suspension,
            "NO_DECISION_AUTOMATIZADA" => DerechoTitular.NoDecisionAutomatizada,
            _ => Error.Funcional(
                "E-AUD-DERECHO-INVALIDO",
                "El derecho solicitado debe ser ACCESO, RECTIFICACION, ELIMINACION, OPOSICION, PORTABILIDAD, SUSPENSION o NO_DECISION_AUTOMATIZADA."),
        };
    }

    /// <summary>Devuelve el literal canónico persistido en <c>aud_solicitud_derecho_datos.derecho</c>.</summary>
    public string DerechoComoTexto() => DerechoATexto(Derecho);

    /// <summary>Convierte un <see cref="DerechoTitular"/> a su literal SQLite.</summary>
    public static string DerechoATexto(DerechoTitular derecho) => derecho switch
    {
        DerechoTitular.Acceso => "ACCESO",
        DerechoTitular.Rectificacion => "RECTIFICACION",
        DerechoTitular.Eliminacion => "ELIMINACION",
        DerechoTitular.Oposicion => "OPOSICION",
        DerechoTitular.Portabilidad => "PORTABILIDAD",
        DerechoTitular.Suspension => "SUSPENSION",
        DerechoTitular.NoDecisionAutomatizada => "NO_DECISION_AUTOMATIZADA",
        _ => throw new ArgumentOutOfRangeException(nameof(derecho), derecho, "Derecho LOPDP no soportado."),
    };

    /// <summary>Convierte el literal del resultado al enumerado de dominio.</summary>
    public static Resultado<ResultadoSolicitudDerecho> ParsearResultado(string? resultadoTexto)
    {
        var limpio = resultadoTexto?.Trim().ToUpperInvariant() ?? string.Empty;
        return limpio switch
        {
            "ATENDIDA" => ResultadoSolicitudDerecho.Atendida,
            "NEGADA" => ResultadoSolicitudDerecho.Negada,
            _ => Error.Funcional(
                "E-AUD-RESULTADO-INVALIDO",
                "El resultado de atención de la solicitud debe ser ATENDIDA o NEGADA."),
        };
    }

    /// <summary>Devuelve el literal SQLite del resultado (<c>ATENDIDA</c> o <c>NEGADA</c>).</summary>
    public static string ResultadoATexto(ResultadoSolicitudDerecho resultado) => resultado switch
    {
        ResultadoSolicitudDerecho.Atendida => "ATENDIDA",
        ResultadoSolicitudDerecho.Negada => "NEGADA",
        _ => throw new ArgumentOutOfRangeException(nameof(resultado), resultado, "Resultado de solicitud no soportado."),
    };

    /// <summary>Convierte el formato de exportación de portabilidad al enumerado de dominio.</summary>
    public static Resultado<FormatoExportacionPortabilidad> ParsearFormatoPortabilidad(string? formatoTexto)
    {
        var limpio = formatoTexto?.Trim().ToUpperInvariant() ?? string.Empty;
        return limpio switch
        {
            "CSV" => FormatoExportacionPortabilidad.Csv,
            "JSON" => FormatoExportacionPortabilidad.Json,
            _ => Error.Funcional(
                "E-AUD-FORMATO-PORTABILIDAD",
                "El formato de exportación de portabilidad debe ser CSV o JSON."),
        };
    }

    /// <summary>Devuelve el literal canónico del formato de portabilidad.</summary>
    public static string FormatoPortabilidadATexto(FormatoExportacionPortabilidad formato) => formato switch
    {
        FormatoExportacionPortabilidad.Csv => "CSV",
        FormatoExportacionPortabilidad.Json => "JSON",
        _ => throw new ArgumentOutOfRangeException(nameof(formato), formato, "Formato de portabilidad no soportado."),
    };

    /// <summary>
    /// Calcula la fecha límite legal a partir de la fecha de recepción, el valor y unidad del parámetro
    /// vigente en <c>reg_parametro_normativo</c> (<c>DIAS</c> calendario o <c>DIAS_TERMINO</c> hábiles
    /// excluyendo fines de semana y feriados vigentes; CA-2).
    /// </summary>
    public static Resultado<DateOnly> CalcularFechaLimite(
        DateOnly fechaRecepcion,
        long valorPlazo,
        string unidadPlazo,
        IReadOnlyCollection<DateOnly>? feriadosVigentes = null)
    {
        if (fechaRecepcion == default)
        {
            return Error.Funcional("E-AUD-FECHA-RECEPCION", "La fecha de recepción de la solicitud es obligatoria.");
        }

        if (valorPlazo <= 0 || valorPlazo > 3650)
        {
            return Error.Funcional(
                "E-REG-PARAMETRO-PLAZO",
                "El valor del parámetro normativo de plazo debe ser positivo y encontrarse dentro de rango.");
        }

        var dias = (int)valorPlazo;
        var unidad = unidadPlazo?.Trim().ToUpperInvariant() ?? string.Empty;
        return unidad switch
        {
            "DIAS" => fechaRecepcion.AddDays(dias),
            "DIAS_TERMINO" => SumarDiasTermino(fechaRecepcion, dias, feriadosVigentes),
            _ => Error.Tecnico(
                "E-REG-UNIDAD-PARAMETRO",
                $"La unidad normativa '{unidadPlazo}' no es compatible con el cálculo de plazos de derechos LOPDP (DIAS o DIAS_TERMINO)."),
        };
    }

    /// <summary>Registra una nueva solicitud de derecho del titular con la fecha límite calculada.</summary>
    public static Resultado<SolicitudDerechoDatos> Registrar(
        Guid solicitudDerechoId,
        Guid socioId,
        DerechoTitular derecho,
        DateTimeOffset recibidaUtc,
        DateOnly fechaLimite)
    {
        if (solicitudDerechoId == Guid.Empty)
        {
            return Error.Funcional("E-AUD-SOLICITUD-ID", "El identificador de la solicitud de derechos es obligatorio.");
        }

        if (socioId == Guid.Empty)
        {
            return Error.Funcional("E-PER-SOCIO-ID", "El identificador del socio titular es obligatorio.");
        }

        if (recibidaUtc == default)
        {
            return Error.Funcional("E-AUD-FECHA-RECEPCION", "La fecha y hora UTC de recepción es obligatoria.");
        }

        var utc = recibidaUtc.ToUniversalTime();
        var fechaRecepcion = DateOnly.FromDateTime(utc.UtcDateTime);
        if (fechaLimite == default || fechaLimite < fechaRecepcion)
        {
            return Error.Funcional(
                "E-AUD-FECHA-LIMITE",
                "La fecha límite de atención no puede ser anterior a la fecha de recepción.");
        }

        return new SolicitudDerechoDatos(
            solicitudDerechoId,
            socioId,
            derecho,
            utc,
            fechaLimite,
            respondidaUtc: null,
            resultado: null);
    }

    /// <summary>
    /// Documenta la respuesta de la solicitud verificando que no haya sido respondida antes y
    /// exigiendo el sustento de conservación documental cuando el derecho implica supresión, oposición
    /// o suspensión y subsisten plazos legales de conservación (RGLOPDP Art. 9, SEPS-2025-0174 Art. 53; CA-3).
    /// </summary>
    public Resultado Responder(
        DateTimeOffset respondidaUtc,
        ResultadoSolicitudDerecho resultado,
        string motivo,
        bool subsisteConservacionLegal,
        string? sustentoConservacion = null)
    {
        if (RespondidaUtc.HasValue)
        {
            return Error.Funcional(
                "E-AUD-SOLICITUD-YA-RESPONDIDA",
                "La solicitud de derechos del titular ya cuenta con una respuesta registrada.");
        }

        if (respondidaUtc == default)
        {
            return Error.Funcional("E-AUD-FECHA-RESPUESTA", "La fecha UTC de respuesta es obligatoria.");
        }

        var respuestaUtc = respondidaUtc.ToUniversalTime();
        if (respuestaUtc < RecibidaUtc)
        {
            return Error.Funcional(
                "E-AUD-FECHA-RESPUESTA",
                "La fecha de respuesta no puede ser anterior a la recepción de la solicitud.");
        }

        var motivoLimpio = motivo?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(motivoLimpio) || motivoLimpio.Length > LongitudMaximaMotivo)
        {
            return Error.Funcional(
                "E-AUD-MOTIVO-REQUERIDO",
                "Debe registrar el motivo de la respuesta dentro del límite de 2000 caracteres.");
        }

        var esDerechoAfectadoPorConservacion = Derecho is DerechoTitular.Eliminacion
            or DerechoTitular.Oposicion
            or DerechoTitular.Suspension;

        if (esDerechoAfectadoPorConservacion && subsisteConservacionLegal)
        {
            var sustentoLimpio = sustentoConservacion?.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(sustentoLimpio))
            {
                return Error.Funcional(
                    "E-AUD-SUSTENTO-CONSERVACION-REQUERIDO",
                    "Mientras subsistan plazos legales de conservación documental (10 años físico y 15 años digital), debe registrar el sustento de conservación en la respuesta sin borrado físico.");
            }

            if (Derecho == DerechoTitular.Eliminacion && resultado == ResultadoSolicitudDerecho.Atendida)
            {
                return Error.Funcional(
                    "E-AUD-CONSERVACION-DOCUMENTAL",
                    "No procede ejecutar ni marcar como ATENDIDA la eliminación física mientras subsistan plazos legales de conservación documental (RGLOPDP Art. 9, SEPS-2025-0174 Art. 53); registre la respuesta como NEGADA con su sustento.");
            }
        }

        RespondidaUtc = respuestaUtc;
        Resultado = resultado;
        return Comun.Resultado.Exito();
    }

    /// <summary>
    /// Valida las precondiciones normativas para ejecutar la exportación estructurada de portabilidad
    /// (LOPDP Arts. 17 y 18, SPDP-SPD-2025-0030-R Art. 22; CA-6).
    /// </summary>
    public Resultado ValidarPortabilidad(
        bool titularAcreditado,
        bool tratamientoAutomatizado,
        bool existeExcepcionLegal,
        string? detalleExcepcionLegal = null)
    {
        if (Derecho != DerechoTitular.Portabilidad)
        {
            return Error.Funcional(
                "E-AUD-NO-ES-PORTABILIDAD",
                "La exportación estructurada de datos solo puede ejecutarse sobre una solicitud de derecho de PORTABILIDAD.");
        }

        if (!titularAcreditado)
        {
            return Error.Funcional(
                "E-AUD-SOLICITANTE-NO-ACREDITADO",
                "El solicitante no ha acreditado su identidad como titular conforme al Art. 18 de la LOPDP.");
        }

        if (!tratamientoAutomatizado)
        {
            return Error.Funcional(
                "E-AUD-PORTABILIDAD-NO-AUTOMATIZADA",
                "La portabilidad aplica únicamente a datos tratados por medios automatizados (LOPDP Art. 17).");
        }

        if (existeExcepcionLegal)
        {
            var detalle = string.IsNullOrWhiteSpace(detalleExcepcionLegal)
                ? "Existe una excepción legal u obligación contractual vigente que impide la portabilidad (LOPDP Art. 18)."
                : detalleExcepcionLegal.Trim();
            return Error.Funcional("E-AUD-PORTABILIDAD-EXCEPCION-LEGAL", detalle);
        }

        return Comun.Resultado.Exito();
    }

    /// <summary>Indica si la respuesta se registra dentro de la fecha límite legal.</summary>
    public bool EstaDentroDePlazo(DateOnly fechaEvaluacion) => fechaEvaluacion <= FechaLimite;

    /// <summary>Reconstruye una solicitud persistida desde almacenamiento SQLite.</summary>
    public static SolicitudDerechoDatos Reconstruir(
        Guid solicitudDerechoId,
        Guid socioId,
        DerechoTitular derecho,
        DateTimeOffset recibidaUtc,
        DateOnly fechaLimite,
        DateTimeOffset? respondidaUtc,
        ResultadoSolicitudDerecho? resultado) =>
        new(
            solicitudDerechoId,
            socioId,
            derecho,
            recibidaUtc.ToUniversalTime(),
            fechaLimite,
            respondidaUtc?.ToUniversalTime(),
            respondidaUtc.HasValue ? resultado : null);

    private static DateOnly SumarDiasTermino(
        DateOnly fechaInicio,
        int diasTermino,
        IReadOnlyCollection<DateOnly>? feriadosVigentes)
    {
        var feriados = feriadosVigentes is { Count: > 0 }
            ? new HashSet<DateOnly>(feriadosVigentes)
            : [];

        var actual = fechaInicio;
        var contados = 0;
        while (contados < diasTermino)
        {
            actual = actual.AddDays(1);
            if (actual.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            {
                continue;
            }

            if (feriados.Contains(actual))
            {
                continue;
            }

            contados++;
        }

        return actual;
    }
}
