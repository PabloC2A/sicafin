using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.AuditoriaInterna;

/// <summary>
/// Auditor registrado y calificado ante la SEPS para ejecutar auditorías internas, externas,
/// arqueos, revisiones de cartera o inspecciones (<c>aud_auditor</c>, <c>SCRUM-119</c>, <c>SEPS-2025-0148</c>).
/// </summary>
public sealed class Auditor
{
    public const string TipoExterno = "EXTERNO";
    public const string TipoInterno = "INTERNO";
    public const string TipoOrganoDeControl = "ORGANO_DE_CONTROL";
    public const string TipoSeps = "SEPS";

    public const string RolAuditor = "AUDITOR";

    public const string CodigoErrorDatos = "E-AUD-DATOS-AUDITOR";
    public const string CodigoErrorIndependencia = "E-AUD-INDEPENDENCIA";

    private const int LongitudMaximaRegistro = 200;

    private static readonly HashSet<string> TiposPermitidos = new(StringComparer.Ordinal)
    {
        TipoExterno,
        TipoInterno,
        TipoOrganoDeControl,
        TipoSeps,
    };

    private Auditor(
        Guid auditorId,
        Guid personaId,
        string tipo,
        string registroCalificacionSeps)
    {
        AuditorId = auditorId;
        PersonaId = personaId;
        Tipo = tipo;
        RegistroCalificacionSeps = registroCalificacionSeps;
    }

    /// <summary>Identificador único UUID v7 del auditor.</summary>
    public Guid AuditorId { get; }

    /// <summary>Identificador de la persona natural o jurídica (<c>per_persona</c>).</summary>
    public Guid PersonaId { get; }

    /// <summary>Tipo de auditor (<c>EXTERNO</c>, <c>INTERNO</c>, <c>ORGANO_DE_CONTROL</c> o <c>SEPS</c>).</summary>
    public string Tipo { get; }

    /// <summary>Número o código de calificación vigente otorgado por la SEPS.</summary>
    public string RegistroCalificacionSeps { get; }

    /// <summary>Crea un nuevo auditor validando sus invariantes normativas.</summary>
    public static Resultado<Auditor> Crear(
        Guid personaId,
        string? tipo,
        string? registroCalificacionSeps,
        Guid? auditorId = null)
    {
        var id = auditorId ?? Guid.CreateVersion7();
        if (id == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El identificador del auditor es obligatorio.");
        }

        if (personaId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "La persona asociada al auditor es obligatoria.");
        }

        var tipoNormalizado = NormalizarTipo(tipo);
        if (tipoNormalizado is null)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                "El tipo de auditor debe ser EXTERNO, INTERNO, ORGANO_DE_CONTROL o SEPS.");
        }

        var registroNormalizado = NormalizarRegistro(registroCalificacionSeps);
        if (registroNormalizado.EsFallo)
        {
            return registroNormalizado.Error;
        }

        return new Auditor(id, personaId, tipoNormalizado, registroNormalizado.Valor);
    }

    /// <summary>Reconstruye un auditor desde persistencia.</summary>
    public static Auditor Reconstruir(
        Guid auditorId,
        Guid personaId,
        string tipo,
        string registroCalificacionSeps)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tipo);
        ArgumentException.ThrowIfNullOrWhiteSpace(registroCalificacionSeps);

        return new Auditor(auditorId, personaId, tipo.Trim().ToUpperInvariant(), registroCalificacionSeps.Trim());
    }

    /// <summary>
    /// Actualiza la calificación SEPS (y opcionalmente el tipo) cuando un auditor renueva su registro
    /// (<c>Auditor.actualizarCalificacion</c>, <c>SCRUM-119 CA-2</c>).
    /// </summary>
    public Resultado<Auditor> ActualizarCalificacion(
        string? nuevoRegistroCalificacionSeps,
        string? nuevoTipo = null)
    {
        var tipoFinal = string.IsNullOrWhiteSpace(nuevoTipo) ? Tipo : NormalizarTipo(nuevoTipo);
        if (tipoFinal is null)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                "El tipo de auditor debe ser EXTERNO, INTERNO, ORGANO_DE_CONTROL o SEPS.");
        }

        var registroNormalizado = NormalizarRegistro(nuevoRegistroCalificacionSeps);
        if (registroNormalizado.EsFallo)
        {
            return registroNormalizado.Error;
        }

        return new Auditor(AuditorId, PersonaId, tipoFinal, registroNormalizado.Valor);
    }

    /// <summary>
    /// Valida la independencia del auditor según <c>DEC-89</c> y <c>DEC-103</c>: el rol <c>AUDITOR</c>
    /// es incompatible con los otros roles operativos de la caja.
    /// </summary>
    public static Resultado ValidarIndependencia(IReadOnlyCollection<string> rolesActivos)
    {
        ArgumentNullException.ThrowIfNull(rolesActivos);

        if (rolesActivos.Count == 0)
        {
            return Error.Funcional(
                CodigoErrorIndependencia,
                "El auditor debe contar con el rol Auditor activo y mantener independencia de roles operativos.");
        }

        foreach (var rol in rolesActivos)
        {
            if (!string.Equals(rol?.Trim(), RolAuditor, StringComparison.OrdinalIgnoreCase))
            {
                return Error.Funcional(
                    CodigoErrorIndependencia,
                    "El auditor debe mantener independencia y no puede acumular roles operativos incompatibles.");
            }
        }

        return Resultado.Exito();
    }

    private static string? NormalizarTipo(string? tipo)
    {
        if (string.IsNullOrWhiteSpace(tipo))
        {
            return null;
        }

        var normalizado = tipo.Trim().ToUpperInvariant();
        return TiposPermitidos.Contains(normalizado) ? normalizado : null;
    }

    private static Resultado<string> NormalizarRegistro(string? registro)
    {
        if (string.IsNullOrWhiteSpace(registro))
        {
            return Error.Funcional(CodigoErrorDatos, "El registro de calificación SEPS del auditor es obligatorio.");
        }

        var normalizado = registro.Trim();
        if (normalizado.Length > LongitudMaximaRegistro)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                "El registro de calificación SEPS del auditor supera los 200 caracteres permitidos.");
        }

        return normalizado;
    }
}
