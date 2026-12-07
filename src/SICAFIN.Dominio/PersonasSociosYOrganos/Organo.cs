using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.PersonasSociosYOrganos;

/// <summary>Tipo de órgano institucional permitido por <c>gob_organo.tipo</c> (<c>SCRUM-43 / CA-11</c>).</summary>
public enum TipoOrgano
{
    /// <summary>Órgano de gobierno (asamblea general o de representantes).</summary>
    Gobierno,

    /// <summary>Órgano directivo de la caja.</summary>
    Directivo,

    /// <summary>Órgano de control interno.</summary>
    Control,

    /// <summary>Comité de crédito.</summary>
    ComiteCredito,

    /// <summary>Comité electoral.</summary>
    Electoral,

    /// <summary>Comité de cumplimiento (prevención de lavado, <c>DEC-93</c>).</summary>
    Cumplimiento,
}

/// <summary>Modalidad de asamblea permitida por <c>gob_organo.modalidad_asamblea</c> (<c>SCRUM-43 / CA-11</c>).</summary>
public enum ModalidadAsamblea
{
    /// <summary>Asamblea general de socios.</summary>
    Socios,

    /// <summary>Asamblea de representantes (<c>SEPS-2025-0148</c> Art. 31).</summary>
    Representantes,
}

/// <summary>
/// Órgano institucional de gobierno, dirección, control o comité (<c>gob_organo</c>;
/// <c>SCRUM-43 / CU-D4.3 CA-11</c>, <c>DEC-101</c>; extendido posteriormente por <c>SCRUM-106</c>).
/// </summary>
public sealed class Organo
{
    private Organo(
        Guid organoId,
        TipoOrgano tipo,
        bool esUnipersonal,
        ModalidadAsamblea modalidadAsamblea)
    {
        OrganoId = organoId;
        Tipo = tipo;
        EsUnipersonal = esUnipersonal;
        ModalidadAsamblea = modalidadAsamblea;
    }

    /// <summary>Identificador único del órgano (<c>gob_organo.organo_id</c>).</summary>
    public Guid OrganoId { get; }

    /// <summary>Tipo de órgano registrado.</summary>
    public TipoOrgano Tipo { get; }

    /// <summary>Indica si el órgano es unipersonal (un solo integrante habilitado).</summary>
    public bool EsUnipersonal { get; }

    /// <summary>Modalidad de asamblea aplicable (<c>SOCIOS</c> o <c>REPRESENTANTES</c>).</summary>
    public ModalidadAsamblea ModalidadAsamblea { get; }

    /// <summary>
    /// Crea un órgano institucional validando sus invariantes de dominio (<c>DEC-101</c>, <c>CA-11</c>).
    /// </summary>
    public static Resultado<Organo> Crear(
        Guid organoId,
        TipoOrgano tipo,
        bool esUnipersonal,
        ModalidadAsamblea modalidadAsamblea)
    {
        if (organoId == Guid.Empty)
        {
            return Error.Funcional("E-GOB-ORGANO-ID", "El identificador del órgano es obligatorio.");
        }

        if (!Enum.IsDefined(tipo))
        {
            return Error.Funcional("E-GOB-TIPO-ORGANO", "El tipo de órgano indicado no es válido.");
        }

        if (!Enum.IsDefined(modalidadAsamblea))
        {
            return Error.Funcional("E-GOB-MODALIDAD-ASAMBLEA", "La modalidad de asamblea indicada no es válida.");
        }

        if (tipo == TipoOrgano.Gobierno && esUnipersonal)
        {
            return Error.Funcional(
                "E-GOB-ORGANO-UNIPERSONAL-NO-APLICA",
                "El órgano de gobierno es colegiado y no puede registrarse como unipersonal.");
        }

        return new Organo(organoId, tipo, esUnipersonal, modalidadAsamblea);
    }

    /// <summary>Reconstruye un órgano persistido en <c>gob_organo</c>.</summary>
    public static Organo Reconstruir(
        Guid organoId,
        TipoOrgano tipo,
        bool esUnipersonal,
        ModalidadAsamblea modalidadAsamblea) =>
        new(organoId, tipo, esUnipersonal, modalidadAsamblea);

    /// <summary>Convierte un literal persistido hacia <see cref="TipoOrgano"/>.</summary>
    public static Resultado<TipoOrgano> ParsearTipo(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "GOBIERNO" => TipoOrgano.Gobierno,
            "DIRECTIVO" => TipoOrgano.Directivo,
            "CONTROL" => TipoOrgano.Control,
            "COMITE_CREDITO" => TipoOrgano.ComiteCredito,
            "ELECTORAL" => TipoOrgano.Electoral,
            "CUMPLIMIENTO" => TipoOrgano.Cumplimiento,
            _ => Error.Funcional("E-GOB-TIPO-ORGANO", "El tipo de órgano indicado no es válido."),
        };

    /// <summary>Convierte un literal persistido hacia <see cref="ModalidadAsamblea"/>.</summary>
    public static Resultado<ModalidadAsamblea> ParsearModalidadAsamblea(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "SOCIOS" => ModalidadAsamblea.Socios,
            "REPRESENTANTES" => ModalidadAsamblea.Representantes,
            _ => Error.Funcional("E-GOB-MODALIDAD-ASAMBLEA", "La modalidad de asamblea indicada no es válida."),
        };

    /// <summary>Devuelve el literal canónico persistido en <c>gob_organo.tipo</c>.</summary>
    public string TipoComoTexto() => Tipo switch
    {
        TipoOrgano.Gobierno => "GOBIERNO",
        TipoOrgano.Directivo => "DIRECTIVO",
        TipoOrgano.Control => "CONTROL",
        TipoOrgano.ComiteCredito => "COMITE_CREDITO",
        TipoOrgano.Electoral => "ELECTORAL",
        TipoOrgano.Cumplimiento => "CUMPLIMIENTO",
        _ => throw new InvalidOperationException("Tipo de órgano no soportado."),
    };

    /// <summary>Devuelve el literal canónico persistido en <c>gob_organo.modalidad_asamblea</c>.</summary>
    public string ModalidadAsambleaComoTexto() => ModalidadAsamblea switch
    {
        ModalidadAsamblea.Socios => "SOCIOS",
        ModalidadAsamblea.Representantes => "REPRESENTANTES",
        _ => throw new InvalidOperationException("Modalidad de asamblea no soportada."),
    };

    /// <summary>Posesiona a un socio como dignatario en este órgano (<c>CU-D4.1</c>).</summary>
    public Resultado<Dignatario> Posesionar(
        Guid dignatarioId,
        Guid socioId,
        string? cargo,
        string? calidad,
        DateOnly fechaPosesion,
        Dinero? caucion = null) =>
        Dignatario.Crear(dignatarioId, this, socioId, cargo, calidad, fechaPosesion, caucion);

    /// <summary>Registra el cese de un dignatario perteneciente a este órgano (<c>CU-D4.1</c>, Flujo 1a).</summary>
    public Resultado Cesar(Dignatario dignatario, DateOnly fechaCese, string? motivoCese)
    {
        if (dignatario is null)
        {
            return Error.Funcional("E-GOB-DIGNATARIO", "El dignatario indicado es obligatorio.");
        }

        if (dignatario.Organo.OrganoId != OrganoId)
        {
            return Error.Funcional(
                "E-GOB-ORGANO-INCOMPATIBLE",
                "El dignatario no pertenece al órgano institucional indicado.");
        }

        return dignatario.Cesar(fechaCese, motivoCese);
    }
}
