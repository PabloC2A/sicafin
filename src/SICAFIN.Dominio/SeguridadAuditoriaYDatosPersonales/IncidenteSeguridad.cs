using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;

/// <summary>Clasificación de incidente de seguridad admitida en <c>aud_incidente_seguridad.tipo</c>.</summary>
public enum TipoIncidenteSeguridad
{
    /// <summary>Acceso no autorizado o indebido a sistemas o datos.</summary>
    AccesoIndebido,

    /// <summary>Divulgación, exfiltración o fuga de información.</summary>
    Fuga,

    /// <summary>Modificación o alteración no autorizada de datos o sistemas.</summary>
    Alteracion,

    /// <summary>Pérdida o indisponibilidad de información o soportes.</summary>
    Perdida,
}

/// <summary>
/// Raíz de agregado de incidentes de seguridad y vulneraciones de datos personales
/// (<c>aud_incidente_seguridad</c>; <c>CU-D13.8</c>, <c>SCRUM-111</c>, LOPDP Arts. 43 y 46).
/// </summary>
public sealed class IncidenteSeguridad
{
    /// <summary>Parámetro normativo para notificación a SPDP, SEPS y CSIRT (LOPDP Art. 43).</summary>
    public const string CodigoParametroPlazoAutoridades = "PLAZO_NOTIFICACION_VULNERACION";

    /// <summary>Parámetro normativo para notificación a los titulares afectados (LOPDP Art. 46).</summary>
    public const string CodigoParametroPlazoTitulares = "PLAZO_NOTIFICACION_TITULAR";

    /// <summary>Parámetro normativo para aviso del encargado al responsable (LOPDP Art. 43 inc. 2).</summary>
    public const string CodigoParametroPlazoEncargado = "PLAZO_NOTIFICACION_ENCARGADO";

    /// <summary>Longitud máxima permitida en SQLite para justificación de riesgo y medidas.</summary>
    public const int LongitudMaximaTexto = 2000;

    private IncidenteSeguridad(
        Guid incidenteId,
        DateTimeOffset detectadoUtc,
        DateTimeOffset? fechaConocimientoUtc,
        TipoIncidenteSeguridad tipo,
        bool afectaDatosPersonales,
        int titularesAfectados,
        DateTimeOffset? notificadoAutoridadUtc,
        DateTimeOffset? notificadoSepsUtc,
        DateTimeOffset? notificadoCsirtUtc,
        DateTimeOffset? notificadoTitularesUtc,
        DateTimeOffset? notificadoDesdeEncargadoUtc,
        bool riesgoImprobable,
        string? justificacionRiesgo,
        string medidas)
    {
        IncidenteId = incidenteId;
        DetectadoUtc = detectadoUtc;
        FechaConocimientoUtc = fechaConocimientoUtc;
        Tipo = tipo;
        AfectaDatosPersonales = afectaDatosPersonales;
        TitularesAfectados = titularesAfectados;
        NotificadoAutoridadUtc = notificadoAutoridadUtc;
        NotificadoSepsUtc = notificadoSepsUtc;
        NotificadoCsirtUtc = notificadoCsirtUtc;
        NotificadoTitularesUtc = notificadoTitularesUtc;
        NotificadoDesdeEncargadoUtc = notificadoDesdeEncargadoUtc;
        RiesgoImprobable = riesgoImprobable;
        JustificacionRiesgo = justificacionRiesgo;
        Medidas = medidas;
    }

    /// <summary>Identificador único del incidente (<c>aud_incidente_seguridad.incidente_id</c>).</summary>
    public Guid IncidenteId { get; }

    /// <summary>Fecha y hora UTC de detección técnica del incidente.</summary>
    public DateTimeOffset DetectadoUtc { get; }

    /// <summary>Fecha y hora UTC en que la entidad tuvo conocimiento de la vulneración o del riesgo.</summary>
    public DateTimeOffset? FechaConocimientoUtc { get; private set; }

    /// <summary>Tipo de incidente de seguridad.</summary>
    public TipoIncidenteSeguridad Tipo { get; }

    /// <summary>Indica si el incidente compromete datos personales.</summary>
    public bool AfectaDatosPersonales { get; }

    /// <summary>Cantidad estimada o confirmada de titulares afectados.</summary>
    public int TitularesAfectados { get; }

    /// <summary>Fecha y hora UTC de notificación manual a la SPDP (Autoridad de Protección de Datos).</summary>
    public DateTimeOffset? NotificadoAutoridadUtc { get; private set; }

    /// <summary>Fecha y hora UTC de notificación manual a la SEPS.</summary>
    public DateTimeOffset? NotificadoSepsUtc { get; private set; }

    /// <summary>Fecha y hora UTC de notificación manual al CSIRT.</summary>
    public DateTimeOffset? NotificadoCsirtUtc { get; private set; }

    /// <summary>Fecha y hora UTC de notificación manual a los titulares afectados.</summary>
    public DateTimeOffset? NotificadoTitularesUtc { get; private set; }

    /// <summary>Fecha y hora UTC de constancia de aviso del encargado del tratamiento al responsable.</summary>
    public DateTimeOffset? NotificadoDesdeEncargadoUtc { get; private set; }

    /// <summary>Indica si aplica la excepción de riesgo improbable (LOPDP Art. 43).</summary>
    public bool RiesgoImprobable { get; private set; }

    /// <summary>Justificación documentada cuando <see cref="RiesgoImprobable"/> es verdadero.</summary>
    public string? JustificacionRiesgo { get; private set; }

    /// <summary>Medidas de contención y/o correctivas documentadas.</summary>
    public string Medidas { get; private set; }

    /// <summary>Convierte el literal de tipo de incidente al enumerado de dominio.</summary>
    public static Resultado<TipoIncidenteSeguridad> ParsearTipo(string? tipoTexto)
    {
        var limpio = tipoTexto?.Trim().ToUpperInvariant() ?? string.Empty;
        return limpio switch
        {
            "ACCESO_INDEBIDO" => TipoIncidenteSeguridad.AccesoIndebido,
            "FUGA" => TipoIncidenteSeguridad.Fuga,
            "ALTERACION" => TipoIncidenteSeguridad.Alteracion,
            "PERDIDA" => TipoIncidenteSeguridad.Perdida,
            _ => Error.Funcional(
                "E-AUD-TIPO-INCIDENTE-INVALIDO",
                "El tipo de incidente debe ser ACCESO_INDEBIDO, FUGA, ALTERACION o PERDIDA."),
        };
    }

    /// <summary>Devuelve el literal canónico SQLite de <see cref="Tipo"/>.</summary>
    public string TipoComoTexto() => TipoATexto(Tipo);

    /// <summary>Convierte <see cref="TipoIncidenteSeguridad"/> a su literal SQLite.</summary>
    public static string TipoATexto(TipoIncidenteSeguridad tipo) => tipo switch
    {
        TipoIncidenteSeguridad.AccesoIndebido => "ACCESO_INDEBIDO",
        TipoIncidenteSeguridad.Fuga => "FUGA",
        TipoIncidenteSeguridad.Alteracion => "ALTERACION",
        TipoIncidenteSeguridad.Perdida => "PERDIDA",
        _ => throw new ArgumentOutOfRangeException(nameof(tipo), tipo, "Tipo de incidente no soportado."),
    };

    /// <summary>
    /// Calcula la fecha límite legal desde <paramref name="fechaBase"/> aplicando el valor y unidad
    /// vigente en <c>reg_parametro_normativo</c> (<c>DIAS</c> o <c>DIAS_TERMINO</c> sin fines de semana
    /// ni feriados vigentes; CA-2).
    /// </summary>
    public static Resultado<DateOnly> CalcularFechaLimite(
        DateOnly fechaBase,
        long valorPlazo,
        string unidadPlazo,
        IReadOnlyCollection<DateOnly>? feriadosVigentes = null)
    {
        if (fechaBase == default)
        {
            return Error.Funcional(
                "E-AUD-FECHA-CONOCIMIENTO",
                "La fecha base de conocimiento es obligatoria para calcular vencimientos.");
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
            "DIAS" => fechaBase.AddDays(dias),
            "DIAS_TERMINO" => SumarDiasTermino(fechaBase, dias, feriadosVigentes),
            _ => Error.Tecnico(
                "E-REG-UNIDAD-PARAMETRO",
                $"La unidad normativa '{unidadPlazo}' no es compatible con el cálculo de plazos de incidentes (DIAS o DIAS_TERMINO)."),
        };
    }

    /// <summary>Registra un nuevo incidente de seguridad con sus medidas iniciales de contención.</summary>
    public static Resultado<IncidenteSeguridad> Registrar(
        Guid incidenteId,
        DateTimeOffset detectadoUtc,
        DateTimeOffset? fechaConocimientoUtc,
        TipoIncidenteSeguridad tipo,
        bool afectaDatosPersonales,
        long titularesAfectados,
        string medidas)
    {
        if (incidenteId == Guid.Empty)
        {
            return Error.Funcional("E-AUD-INCIDENTE-ID", "El identificador del incidente de seguridad es obligatorio.");
        }

        if (detectadoUtc == default)
        {
            return Error.Funcional("E-AUD-FECHA-DETECCION", "La fecha y hora UTC de detección es obligatoria.");
        }

        var detectado = detectadoUtc.ToUniversalTime();
        DateTimeOffset? conocimiento = null;
        if (fechaConocimientoUtc.HasValue)
        {
            if (fechaConocimientoUtc.Value == default)
            {
                return Error.Funcional("E-AUD-FECHA-CONOCIMIENTO", "La fecha de conocimiento indicada no es válida.");
            }

            conocimiento = fechaConocimientoUtc.Value.ToUniversalTime();
            if (conocimiento.Value < detectado)
            {
                return Error.Funcional(
                    "E-AUD-FECHA-CONOCIMIENTO",
                    "La fecha de conocimiento no puede ser anterior a la fecha de detección del incidente.");
            }
        }

        if (titularesAfectados < 0 || titularesAfectados > int.MaxValue)
        {
            return Error.Funcional(
                "E-AUD-TITULARES-AFECTADOS",
                "La cantidad de titulares afectados debe ser un entero no negativo válido.");
        }

        if (!afectaDatosPersonales && titularesAfectados > 0)
        {
            return Error.Funcional(
                "E-AUD-INCIDENTE-DATOS-PERSONALES",
                "Un incidente sin afectación de datos personales no puede registrar titulares afectados.");
        }

        var medidasLimpias = ValidarTextoObligatorio(
            medidas,
            "E-AUD-MEDIDAS-REQUERIDAS",
            "Debe registrar las medidas iniciales de contención dentro del límite de 2000 caracteres.");
        if (medidasLimpias.EsFallo)
        {
            return medidasLimpias.Error;
        }

        return new IncidenteSeguridad(
            incidenteId,
            detectado,
            conocimiento,
            tipo,
            afectaDatosPersonales,
            (int)titularesAfectados,
            notificadoAutoridadUtc: null,
            notificadoSepsUtc: null,
            notificadoCsirtUtc: null,
            notificadoTitularesUtc: null,
            notificadoDesdeEncargadoUtc: null,
            riesgoImprobable: false,
            justificacionRiesgo: null,
            medidas: medidasLimpias.Valor);
    }

    /// <summary>Actualiza las medidas de contención y, opcionalmente, fija la fecha de conocimiento si aún es nula.</summary>
    public Resultado RegistrarContencion(string medidas, DateTimeOffset? fechaConocimientoUtc = null)
    {
        var medidasLimpias = ValidarTextoObligatorio(
            medidas,
            "E-AUD-MEDIDAS-REQUERIDAS",
            "Debe registrar las medidas de contención dentro del límite de 2000 caracteres.");
        if (medidasLimpias.EsFallo)
        {
            return medidasLimpias.Error;
        }

        if (fechaConocimientoUtc.HasValue)
        {
            var resConocimiento = EstablecerFechaConocimiento(fechaConocimientoUtc.Value);
            if (resConocimiento.EsFallo)
            {
                return resConocimiento.Error;
            }
        }

        Medidas = medidasLimpias.Valor;
        return Resultado.Exito();
    }

    /// <summary>Fija la fecha de conocimiento cuando aún no había sido registrada.</summary>
    public Resultado EstablecerFechaConocimiento(DateTimeOffset fechaConocimientoUtc)
    {
        if (fechaConocimientoUtc == default)
        {
            return Error.Funcional("E-AUD-FECHA-CONOCIMIENTO", "La fecha y hora UTC de conocimiento es obligatoria.");
        }

        var conocimiento = fechaConocimientoUtc.ToUniversalTime();
        if (conocimiento < DetectadoUtc)
        {
            return Error.Funcional(
                "E-AUD-FECHA-CONOCIMIENTO",
                "La fecha de conocimiento no puede ser anterior a la detección del incidente.");
        }

        if (FechaConocimientoUtc.HasValue && FechaConocimientoUtc.Value != conocimiento)
        {
            return Error.Funcional(
                "E-AUD-CONOCIMIENTO-YA-REGISTRADO",
                "La fecha de conocimiento ya fue registrada y no puede sobrescribirse.");
        }

        FechaConocimientoUtc = conocimiento;
        return Resultado.Exito();
    }

    /// <summary>
    /// Clasifica el incidente bajo la excepción de riesgo improbable (LOPDP Art. 43; CA-3)
    /// exigiendo justificación documentada.
    /// </summary>
    public Resultado MarcarRiesgoImprobable(string justificacionRiesgo)
    {
        if (!AfectaDatosPersonales)
        {
            return Error.Funcional(
                "E-AUD-RIESGO-SOLO-DATOS-PERSONALES",
                "La excepción de riesgo improbable LOPDP Art. 43 solo aplica a incidentes que afectan datos personales.");
        }

        var justificacionLimpia = ValidarTextoObligatorio(
            justificacionRiesgo,
            "E-AUD-JUSTIFICACION-RIESGO-REQUERIDA",
            "Debe registrar la justificación documentada del riesgo improbable (máximo 2000 caracteres).");
        if (justificacionLimpia.EsFallo)
        {
            return justificacionLimpia.Error;
        }

        RiesgoImprobable = true;
        JustificacionRiesgo = justificacionLimpia.Valor;
        return Resultado.Exito();
    }

    /// <summary>Documenta la notificación manual a la Autoridad de Protección de Datos Personales (SPDP).</summary>
    public Resultado NotificarAutoridad(DateTimeOffset fechaNotificacionUtc)
    {
        var validacion = ValidarNotificacionHaciaTerceros(fechaNotificacionUtc, NotificadoAutoridadUtc, "la SPDP");
        if (validacion.EsFallo)
        {
            return validacion.Error;
        }

        NotificadoAutoridadUtc = validacion.Valor;
        return Resultado.Exito();
    }

    /// <summary>Documenta la notificación manual al organismo de control (SEPS).</summary>
    public Resultado NotificarSeps(DateTimeOffset fechaNotificacionUtc)
    {
        var validacion = ValidarNotificacionHaciaTerceros(fechaNotificacionUtc, NotificadoSepsUtc, "la SEPS");
        if (validacion.EsFallo)
        {
            return validacion.Error;
        }

        NotificadoSepsUtc = validacion.Valor;
        return Resultado.Exito();
    }

    /// <summary>Documenta la notificación manual al CSIRT para coordinación técnica.</summary>
    public Resultado NotificarCsirt(DateTimeOffset fechaNotificacionUtc)
    {
        var validacion = ValidarNotificacionHaciaTerceros(fechaNotificacionUtc, NotificadoCsirtUtc, "el CSIRT");
        if (validacion.EsFallo)
        {
            return validacion.Error;
        }

        NotificadoCsirtUtc = validacion.Valor;
        return Resultado.Exito();
    }

    /// <summary>Documenta la notificación manual a los titulares afectados (LOPDP Art. 46).</summary>
    public Resultado NotificarTitulares(DateTimeOffset fechaNotificacionUtc)
    {
        var validacion = ValidarNotificacionHaciaTerceros(fechaNotificacionUtc, NotificadoTitularesUtc, "los titulares afectados");
        if (validacion.EsFallo)
        {
            return validacion.Error;
        }

        NotificadoTitularesUtc = validacion.Valor;
        return Resultado.Exito();
    }

    /// <summary>Registra la constancia del aviso recibido desde el encargado del tratamiento (LOPDP Art. 43 inc. 2).</summary>
    public Resultado RegistrarNotificacionEncargado(DateTimeOffset fechaNotificacionUtc)
    {
        if (!AfectaDatosPersonales)
        {
            return Error.Funcional(
                "E-AUD-INCIDENTE-SIN-DATOS-PERSONALES",
                "Solo los incidentes con afectación de datos personales registran aviso del encargado del tratamiento.");
        }

        if (fechaNotificacionUtc == default)
        {
            return Error.Funcional("E-AUD-FECHA-NOTIFICACION", "La fecha y hora UTC del aviso del encargado es obligatoria.");
        }

        var utc = fechaNotificacionUtc.ToUniversalTime();
        if (utc < DetectadoUtc)
        {
            return Error.Funcional(
                "E-AUD-FECHA-NOTIFICACION",
                "La fecha del aviso del encargado no puede ser anterior a la detección del incidente.");
        }

        if (NotificadoDesdeEncargadoUtc.HasValue)
        {
            return Error.Funcional(
                "E-AUD-NOTIFICACION-YA-REGISTRADA",
                "La constancia de aviso del encargado ya fue registrada para este incidente.");
        }

        NotificadoDesdeEncargadoUtc = utc;
        return Resultado.Exito();
    }

    /// <summary>
    /// Registra las medidas correctivas de cierre verificando que, cuando afecta datos personales
    /// sin excepción de riesgo improbable, las notificaciones obligatorias estén documentadas (CA-1, CA-3).
    /// </summary>
    public Resultado CerrarConMedidasCorrectivas(string medidasCorrectivas)
    {
        var medidasLimpias = ValidarTextoObligatorio(
            medidasCorrectivas,
            "E-AUD-MEDIDAS-REQUERIDAS",
            "Debe documentar las medidas correctivas definitivas dentro del límite de 2000 caracteres.");
        if (medidasLimpias.EsFallo)
        {
            return medidasLimpias.Error;
        }

        if (AfectaDatosPersonales && !RiesgoImprobable)
        {
            if (!FechaConocimientoUtc.HasValue)
            {
                return Error.Funcional(
                    "E-AUD-FECHA-CONOCIMIENTO-REQUERIDA",
                    "Debe registrar la fecha de conocimiento antes de cerrar un incidente que afecta datos personales.");
            }

            if (!NotificadoAutoridadUtc.HasValue || !NotificadoSepsUtc.HasValue || !NotificadoCsirtUtc.HasValue)
            {
                return Error.Funcional(
                    "E-AUD-NOTIFICACIONES-INCOMPLETAS",
                    "No puede cerrar un incidente con afectación de datos personales sin documentar las notificaciones a SPDP, SEPS y CSIRT, salvo excepción de riesgo improbable.");
            }

            if (TitularesAfectados > 0 && !NotificadoTitularesUtc.HasValue)
            {
                return Error.Funcional(
                    "E-AUD-NOTIFICACIONES-INCOMPLETAS",
                    "Debe documentar la notificación a los titulares afectados antes de cerrar el incidente, salvo excepción de riesgo improbable.");
            }
        }

        Medidas = medidasLimpias.Valor;
        return Resultado.Exito();
    }

    /// <summary>Reconstruye un incidente persistido desde SQLite.</summary>
    public static IncidenteSeguridad Reconstruir(
        Guid incidenteId,
        DateTimeOffset detectadoUtc,
        DateTimeOffset? fechaConocimientoUtc,
        TipoIncidenteSeguridad tipo,
        bool afectaDatosPersonales,
        int titularesAfectados,
        DateTimeOffset? notificadoAutoridadUtc,
        DateTimeOffset? notificadoSepsUtc,
        DateTimeOffset? notificadoCsirtUtc,
        DateTimeOffset? notificadoTitularesUtc,
        DateTimeOffset? notificadoDesdeEncargadoUtc,
        bool riesgoImprobable,
        string? justificacionRiesgo,
        string medidas) =>
        new(
            incidenteId,
            detectadoUtc.ToUniversalTime(),
            fechaConocimientoUtc?.ToUniversalTime(),
            tipo,
            afectaDatosPersonales,
            titularesAfectados,
            notificadoAutoridadUtc?.ToUniversalTime(),
            notificadoSepsUtc?.ToUniversalTime(),
            notificadoCsirtUtc?.ToUniversalTime(),
            notificadoTitularesUtc?.ToUniversalTime(),
            notificadoDesdeEncargadoUtc?.ToUniversalTime(),
            riesgoImprobable,
            justificacionRiesgo,
            medidas);

    private Resultado<DateTimeOffset> ValidarNotificacionHaciaTerceros(
        DateTimeOffset fechaNotificacionUtc,
        DateTimeOffset? valorActual,
        string destinatarioDescripcion)
    {
        if (!AfectaDatosPersonales)
        {
            return Error.Funcional(
                "E-AUD-INCIDENTE-SIN-DATOS-PERSONALES",
                $"Solo los incidentes con afectación de datos personales requieren documentar la notificación a {destinatarioDescripcion}.");
        }

        if (!FechaConocimientoUtc.HasValue)
        {
            return Error.Funcional(
                "E-AUD-FECHA-CONOCIMIENTO-REQUERIDA",
                "Debe registrar la fecha de conocimiento del incidente antes de documentar las notificaciones legales.");
        }

        if (fechaNotificacionUtc == default)
        {
            return Error.Funcional(
                "E-AUD-FECHA-NOTIFICACION",
                $"La fecha y hora UTC de notificación a {destinatarioDescripcion} es obligatoria.");
        }

        var utc = fechaNotificacionUtc.ToUniversalTime();
        if (utc < FechaConocimientoUtc.Value)
        {
            return Error.Funcional(
                "E-AUD-FECHA-NOTIFICACION",
                $"La fecha de notificación a {destinatarioDescripcion} no puede ser anterior a la fecha de conocimiento.");
        }

        if (valorActual.HasValue)
        {
            return Error.Funcional(
                "E-AUD-NOTIFICACION-YA-REGISTRADA",
                $"La notificación a {destinatarioDescripcion} ya fue registrada previamente.");
        }

        return utc;
    }

    private static Resultado<string> ValidarTextoObligatorio(string? texto, string codigoError, string mensajeError)
    {
        var limpio = texto?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(limpio) || limpio.Length > LongitudMaximaTexto)
        {
            return Error.Funcional(codigoError, mensajeError);
        }

        return limpio;
    }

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
