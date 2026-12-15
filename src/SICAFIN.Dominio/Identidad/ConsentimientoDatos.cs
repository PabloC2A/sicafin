using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.Identidad;

/// <summary>
/// Registro inmutable de otorgamiento o revocatoria de consentimiento para el tratamiento de datos
/// personales conforme a la LOPDP Arts. 8 y 12 (<c>per_consentimiento_datos</c>).
/// </summary>
public sealed class ConsentimientoDatos
{
    /// <summary>Longitud máxima de la finalidad permitida por la base de datos.</summary>
    public const int LongitudMaximaFinalidad = 2000;

    private ConsentimientoDatos(
        Guid consentimientoId,
        Guid personaId,
        string finalidad,
        bool otorgado,
        DateTimeOffset fechaUtc,
        Guid? archivoId)
    {
        ConsentimientoId = consentimientoId;
        PersonaId = personaId;
        Finalidad = finalidad;
        Otorgado = otorgado;
        FechaUtc = fechaUtc;
        ArchivoId = archivoId;
    }

    /// <summary>Identificador único del registro de consentimiento.</summary>
    public Guid ConsentimientoId { get; }

    /// <summary>Identificador de la persona titular de los datos.</summary>
    public Guid PersonaId { get; }

    /// <summary>Finalidad específica del tratamiento consentido o revocado.</summary>
    public string Finalidad { get; }

    /// <summary><c>true</c> si otorga el consentimiento; <c>false</c> si registra una revocatoria.</summary>
    public bool Otorgado { get; }

    /// <summary>Marca temporal UTC del evento registrado.</summary>
    public DateTimeOffset FechaUtc { get; }

    /// <summary>Respaldo digital firmado archivado en <c>cmp_archivo_digital</c>, si existe.</summary>
    public Guid? ArchivoId { get; }

    /// <summary>Crea un evento inmutable de otorgamiento exigiendo respaldo documental firmado.</summary>
    public static Resultado<ConsentimientoDatos> CrearOtorgamiento(
        Guid consentimientoId,
        Guid personaId,
        string finalidad,
        DateTimeOffset fechaUtc,
        Guid archivoId)
    {
        if (archivoId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CMP-RESPALDO-REQUERIDO",
                "El otorgamiento de consentimiento requiere el identificador del respaldo digital firmado.");
        }

        return CrearInterno(consentimientoId, personaId, finalidad, otorgado: true, fechaUtc, archivoId);
    }

    /// <summary>Crea un evento inmutable de revocatoria sin modificar ni eliminar registros previos.</summary>
    public static Resultado<ConsentimientoDatos> CrearRevocatoria(
        Guid consentimientoId,
        Guid personaId,
        string finalidad,
        DateTimeOffset fechaUtc,
        Guid? archivoId = null)
    {
        if (archivoId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CMP-ARCHIVO-ID",
                "Si se adjunta respaldo de revocatoria, su identificador debe ser válido.");
        }

        return CrearInterno(consentimientoId, personaId, finalidad, otorgado: false, fechaUtc, archivoId);
    }

    /// <summary>Reconstruye un evento persistido desde <c>per_consentimiento_datos</c>.</summary>
    public static ConsentimientoDatos Reconstruir(
        Guid consentimientoId,
        Guid personaId,
        string finalidad,
        bool otorgado,
        DateTimeOffset fechaUtc,
        Guid? archivoId) =>
        new(consentimientoId, personaId, finalidad, otorgado, fechaUtc.ToUniversalTime(), archivoId);

    private static Resultado<ConsentimientoDatos> CrearInterno(
        Guid consentimientoId,
        Guid personaId,
        string finalidad,
        bool otorgado,
        DateTimeOffset fechaUtc,
        Guid? archivoId)
    {
        if (consentimientoId == Guid.Empty)
        {
            return Error.Funcional(
                "E-PER-CONSENTIMIENTO-ID",
                "El identificador del consentimiento es obligatorio.");
        }

        if (personaId == Guid.Empty)
        {
            return Error.Funcional(
                "E-PER-PERSONA-REQUERIDA",
                "El identificador de la persona es obligatorio.");
        }

        if (fechaUtc == default)
        {
            return Error.Funcional("E-PER-FECHA-CONSENTIMIENTO", "La fecha de consentimiento es obligatoria.");
        }

        var finalidadLimpia = finalidad?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(finalidadLimpia) || finalidadLimpia.Length > LongitudMaximaFinalidad)
        {
            return Error.Funcional(
                "E-PER-FINALIDAD-INVALIDA",
                "La finalidad del consentimiento es obligatoria y no debe superar los 2000 caracteres.");
        }

        return new ConsentimientoDatos(
            consentimientoId,
            personaId,
            finalidadLimpia,
            otorgado,
            fechaUtc.ToUniversalTime(),
            archivoId);
    }
}
