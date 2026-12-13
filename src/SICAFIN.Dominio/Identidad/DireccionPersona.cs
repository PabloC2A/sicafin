using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.Identidad;

/// <summary>Dirección domiciliaria o laboral con vigencia controlada (<c>per_persona_direccion</c>).</summary>
public sealed class DireccionPersona
{
    private DireccionPersona(
        Guid direccionId,
        Guid personaId,
        string parroquiaId,
        string tipo,
        string direccion,
        string? referencia,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta)
    {
        DireccionId = direccionId;
        PersonaId = personaId;
        ParroquiaId = parroquiaId;
        Tipo = tipo;
        Direccion = direccion;
        Referencia = referencia;
        VigenteDesde = vigenteDesde;
        VigenteHasta = vigenteHasta;
    }

    /// <summary>Identificador único de la dirección.</summary>
    public Guid DireccionId { get; }

    /// <summary>Persona titular de la dirección.</summary>
    public Guid PersonaId { get; }

    /// <summary>Parroquia perteneciente a la división territorial (<c>reg_parroquia.parroquia_id</c>).</summary>
    public string ParroquiaId { get; }

    /// <summary>Clasificación de la dirección (<c>DOMICILIO</c> o <c>TRABAJO</c>).</summary>
    public string Tipo { get; }

    /// <summary>Descripción exacta de la dirección.</summary>
    public string Direccion { get; }

    /// <summary>Referencia geográfica opcional.</summary>
    public string? Referencia { get; }

    /// <summary>Inicio de vigencia de la dirección.</summary>
    public DateOnly VigenteDesde { get; }

    /// <summary>Fecha de cierre de vigencia, o <c>null</c> si sigue vigente.</summary>
    public DateOnly? VigenteHasta { get; private set; }

    /// <summary>Crea una dirección validando parroquia, tipo, longitud y rango de vigencia.</summary>
    public static Resultado<DireccionPersona> Crear(
        Guid direccionId,
        Guid personaId,
        string parroquiaId,
        string tipo,
        string direccion,
        string? referencia,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta = null)
    {
        if (direccionId == Guid.Empty || personaId == Guid.Empty)
        {
            return Error.Funcional("E-PER-DIRECCION-ID", "El identificador de dirección y persona es obligatorio.");
        }

        var parroquia = parroquiaId?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(parroquia) || parroquia.Length > 30)
        {
            return Error.Funcional("E-PER-PARROQUIA-INVALIDA", "La parroquia de la dirección es obligatoria y no puede superar 30 caracteres.");
        }

        var tipoNorm = tipo?.Trim().ToUpperInvariant() ?? string.Empty;
        if (tipoNorm is not ("DOMICILIO" or "TRABAJO"))
        {
            return Error.Funcional("E-PER-TIPO-DIRECCION", "El tipo de dirección debe ser DOMICILIO o TRABAJO.");
        }

        var dirNorm = direccion?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(dirNorm) || dirNorm.Length > 2000)
        {
            return Error.Funcional("E-PER-DIRECCION-TEXTO", "La dirección es obligatoria y no puede superar 2000 caracteres.");
        }

        var refNorm = string.IsNullOrWhiteSpace(referencia) ? null : referencia.Trim();
        if (refNorm is not null && refNorm.Length > 200)
        {
            return Error.Funcional("E-PER-DIRECCION-REFERENCIA", "La referencia no puede superar 200 caracteres.");
        }

        if (vigenteDesde == default || vigenteHasta < vigenteDesde)
        {
            return Error.Funcional("E-PER-DIRECCION-VIGENCIA", "La fecha de cierre de la dirección no puede ser anterior al inicio.");
        }

        return new DireccionPersona(direccionId, personaId, parroquia, tipoNorm, dirNorm, refNorm, vigenteDesde, vigenteHasta);
    }

    /// <summary>Reconstruye una dirección persistida desde base de datos.</summary>
    public static DireccionPersona Reconstruir(
        Guid direccionId,
        Guid personaId,
        string parroquiaId,
        string tipo,
        string direccion,
        string? referencia,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta) =>
        new(direccionId, personaId, parroquiaId, tipo, direccion, referencia, vigenteDesde, vigenteHasta);

    /// <summary>Cierra la vigencia de la dirección si aún permanece abierta (<c>E-DAT-004</c> si ya estaba cerrada).</summary>
    public Resultado CerrarVigencia(DateOnly fechaCierre)
    {
        if (VigenteHasta is not null)
        {
            return Error.Funcional(CodigosError.Dat004, "La vigencia de la dirección ya estaba cerrada.");
        }

        if (fechaCierre < VigenteDesde)
        {
            return Error.Funcional("E-PER-DIRECCION-VIGENCIA", "La fecha de cierre no puede ser anterior al inicio.");
        }

        VigenteHasta = fechaCierre;
        return Resultado.Exito();
    }

    /// <summary>Indica si la dirección se encuentra vigente en <paramref name="fecha"/>.</summary>
    public bool EstaVigenteEn(DateOnly fecha) =>
        fecha >= VigenteDesde && (VigenteHasta is null || fecha <= VigenteHasta.Value);

    internal bool SeSolapaCon(DateOnly desde, DateOnly? hasta) =>
        new RangoVigencia(VigenteDesde, VigenteHasta).SeSolapaCon(new(desde, hasta));
}
