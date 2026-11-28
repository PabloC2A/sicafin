using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.PersonasSociosYOrganos;

/// <summary>
/// Raíz de agregado de persona natural o jurídica (<c>per_persona</c>), titular de los
/// consentimientos informados por finalidad según la LOPDP (SCRUM-40).
/// </summary>
public sealed class Persona
{
    private readonly List<ConsentimientoDatos> _consentimientos;

    private Persona(
        Guid personaId,
        string tipoPersona,
        string tipoIdentificacion,
        string identificacion,
        string nombres,
        string? apellidos,
        string? razonSocial,
        IEnumerable<ConsentimientoDatos>? consentimientos)
    {
        PersonaId = personaId;
        TipoPersona = tipoPersona;
        TipoIdentificacion = tipoIdentificacion;
        Identificacion = identificacion;
        Nombres = nombres;
        Apellidos = apellidos;
        RazonSocial = razonSocial;
        _consentimientos = consentimientos is null ? [] : [.. consentimientos];
    }

    /// <summary>Identificador único de la persona (<c>per_persona.persona_id</c>).</summary>
    public Guid PersonaId { get; }

    /// <summary>Clasificación legal (<c>N</c> natural o <c>J</c> jurídica).</summary>
    public string TipoPersona { get; }

    /// <summary>Tipo de documento de identificación (<c>C</c>, <c>R</c>, <c>P</c>, <c>F</c>).</summary>
    public string TipoIdentificacion { get; }

    /// <summary>Número de identificación único en la institución.</summary>
    public string Identificacion { get; }

    /// <summary>Nombres o denominación principal.</summary>
    public string Nombres { get; }

    /// <summary>Apellidos cuando corresponde a persona natural.</summary>
    public string? Apellidos { get; }

    /// <summary>Razón social cuando corresponde a persona jurídica.</summary>
    public string? RazonSocial { get; }

    /// <summary>Historial cronológico e inmutable de consentimientos y revocatorias por finalidad.</summary>
    public IReadOnlyList<ConsentimientoDatos> Consentimientos => _consentimientos.AsReadOnly();

    /// <summary>Reconstruye la persona con su historial persistido de consentimientos.</summary>
    public static Persona Reconstruir(
        Guid personaId,
        string tipoPersona,
        string tipoIdentificacion,
        string identificacion,
        string nombres,
        string? apellidos,
        string? razonSocial,
        IEnumerable<ConsentimientoDatos>? consentimientos = null)
    {
        if (personaId == Guid.Empty)
        {
            throw new ArgumentException("El identificador de persona no puede ser vacío.", nameof(personaId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(tipoPersona);
        ArgumentException.ThrowIfNullOrWhiteSpace(tipoIdentificacion);
        ArgumentException.ThrowIfNullOrWhiteSpace(identificacion);
        ArgumentException.ThrowIfNullOrWhiteSpace(nombres);

        return new Persona(
            personaId,
            tipoPersona.Trim(),
            tipoIdentificacion.Trim(),
            identificacion.Trim(),
            nombres.Trim(),
            apellidos?.Trim(),
            razonSocial?.Trim(),
            consentimientos);
    }

    /// <summary>Indica si la última manifestación registrada para <paramref name="finalidad"/> se encuentra vigente.</summary>
    public bool TieneConsentimientoVigente(string finalidad)
    {
        if (string.IsNullOrWhiteSpace(finalidad))
        {
            return false;
        }

        var finalidadLimpia = finalidad.Trim();
        for (var i = _consentimientos.Count - 1; i >= 0; i--)
        {
            if (string.Equals(_consentimientos[i].Finalidad, finalidadLimpia, StringComparison.OrdinalIgnoreCase))
            {
                return _consentimientos[i].Otorgado;
            }
        }

        return false;
    }

    /// <summary>
    /// Registra un nuevo otorgamiento de consentimiento para la finalidad indicada siempre que no
    /// exista uno ya vigente (<c>Persona.otorgarConsentimiento</c>; CU-D3.2 CA-1).
    /// </summary>
    public Resultado<ConsentimientoDatos> OtorgarConsentimiento(
        Guid consentimientoId,
        string finalidad,
        DateTimeOffset fechaUtc,
        Guid archivoId)
    {
        if (TieneConsentimientoVigente(finalidad))
        {
            return Error.Funcional(
                "E-PER-CONSENTIMIENTO-VIGENTE",
                "La persona ya mantiene un consentimiento vigente para la finalidad indicada.");
        }

        var creacion = ConsentimientoDatos.CrearOtorgamiento(
            consentimientoId,
            PersonaId,
            finalidad,
            fechaUtc,
            archivoId);
        if (creacion.EsFallo)
        {
            return creacion.Error;
        }

        _consentimientos.Add(creacion.Valor);
        return creacion.Valor;
    }

    /// <summary>
    /// Registra la revocatoria sin eliminar los otorgamientos previos cuando la finalidad se
    /// encuentra vigente (<c>Persona.revocarConsentimiento</c>; CU-D3.2 CA-2, LOPDP Art. 12).
    /// </summary>
    public Resultado<ConsentimientoDatos> RevocarConsentimiento(
        Guid consentimientoId,
        string finalidad,
        DateTimeOffset fechaUtc,
        Guid? archivoId = null)
    {
        var finalidadLimpia = finalidad?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(finalidadLimpia) || finalidadLimpia.Length > ConsentimientoDatos.LongitudMaximaFinalidad)
        {
            return Error.Funcional(
                "E-PER-FINALIDAD-INVALIDA",
                "La finalidad del consentimiento es obligatoria y no debe superar los 2000 caracteres.");
        }

        if (!TieneConsentimientoVigente(finalidadLimpia))
        {
            return Error.Funcional(
                "E-PER-SIN-CONSENTIMIENTO",
                "No existe un consentimiento vigente para revocar en la finalidad indicada.");
        }

        var revocatoria = ConsentimientoDatos.CrearRevocatoria(
            consentimientoId,
            PersonaId,
            finalidadLimpia,
            fechaUtc,
            archivoId);
        if (revocatoria.EsFallo)
        {
            return revocatoria.Error;
        }

        _consentimientos.Add(revocatoria.Valor);
        return revocatoria.Valor;
    }
}
