using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;

/// <summary>
/// Registro inmutable de acceso o consulta a datos personales del socio (<c>aud_log_acceso_dato</c>;
/// <c>SCRUM-62</c>, <c>SCRUM-110</c>, LOPDP).
/// </summary>
public sealed class AccesoDatoPersonal
{
    /// <summary>Longitud máxima de <c>aud_log_acceso_dato.dato</c>.</summary>
    public const int LongitudMaximaDato = 200;

    /// <summary>Longitud máxima de <c>aud_log_acceso_dato.finalidad</c>.</summary>
    public const int LongitudMaximaFinalidad = 2000;

    private AccesoDatoPersonal(
        Guid accesoId,
        Guid sesionUsuarioId,
        Guid socioId,
        string dato,
        string finalidad,
        DateTimeOffset fechaUtc)
    {
        AccesoId = accesoId;
        SesionUsuarioId = sesionUsuarioId;
        SocioId = socioId;
        Dato = dato;
        Finalidad = finalidad;
        FechaUtc = fechaUtc;
    }

    /// <summary>Identificador único del registro de acceso (<c>aud_log_acceso_dato.acceso_id</c>).</summary>
    public Guid AccesoId { get; }

    /// <summary>Sesión autenticada que realizó el acceso (<c>aud_log_acceso_dato.sesion_usuario_id</c>).</summary>
    public Guid SesionUsuarioId { get; }

    /// <summary>Socio titular cuyo dato personal fue consultado o exportado (<c>aud_log_acceso_dato.socio_id</c>).</summary>
    public Guid SocioId { get; }

    /// <summary>Categoría o descripción acotada del dato consultado.</summary>
    public string Dato { get; }

    /// <summary>Finalidad legítima documentada del acceso.</summary>
    public string Finalidad { get; }

    /// <summary>Instante UTC en que ocurrió el acceso.</summary>
    public DateTimeOffset FechaUtc { get; }

    /// <summary>Crea un registro de acceso a datos personales validando sus invariantes.</summary>
    public static Resultado<AccesoDatoPersonal> Crear(
        Guid accesoId,
        Guid sesionUsuarioId,
        Guid socioId,
        string dato,
        string finalidad,
        DateTimeOffset fechaUtc)
    {
        if (accesoId == Guid.Empty)
        {
            return Error.Funcional("E-AUD-ACCESO-ID", "El identificador del registro de acceso es obligatorio.");
        }

        if (sesionUsuarioId == Guid.Empty)
        {
            return Error.Funcional("E-SEG-SESION", "La sesión de usuario es obligatoria para registrar el acceso a datos personales.");
        }

        if (socioId == Guid.Empty)
        {
            return Error.Funcional("E-PER-SOCIO-ID", "El identificador del socio titular es obligatorio.");
        }

        var datoLimpio = dato?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(datoLimpio) || datoLimpio.Length > LongitudMaximaDato)
        {
            return Error.Funcional(
                "E-AUD-ACCESO-DATO",
                "La descripción del dato accedido es obligatoria y no debe superar 200 caracteres.");
        }

        var finalidadLimpia = finalidad?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(finalidadLimpia) || finalidadLimpia.Length > LongitudMaximaFinalidad)
        {
            return Error.Funcional(
                "E-AUD-ACCESO-FINALIDAD",
                "La finalidad del acceso a datos personales es obligatoria y no debe superar 2000 caracteres.");
        }

        if (fechaUtc == default)
        {
            return Error.Funcional("E-AUD-ACCESO-FECHA", "La fecha UTC del acceso a datos personales es obligatoria.");
        }

        return new AccesoDatoPersonal(
            accesoId,
            sesionUsuarioId,
            socioId,
            datoLimpio,
            finalidadLimpia,
            fechaUtc.ToUniversalTime());
    }

    /// <summary>Reconstruye un registro persistido de <c>aud_log_acceso_dato</c>.</summary>
    public static AccesoDatoPersonal Reconstruir(
        Guid accesoId,
        Guid sesionUsuarioId,
        Guid socioId,
        string dato,
        string finalidad,
        DateTimeOffset fechaUtc) =>
        new(accesoId, sesionUsuarioId, socioId, dato, finalidad, fechaUtc.ToUniversalTime());
}
