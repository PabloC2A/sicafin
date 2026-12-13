using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.Identidad;

/// <summary>Relación de parentesco, sociedad o dependencia (<c>per_persona_relacion</c>).</summary>
public sealed class RelacionPersona
{
    private RelacionPersona(
        Guid relacionId,
        Guid personaOrigenId,
        Guid personaDestinoId,
        Guid tipoRelacionId,
        int? grado,
        long? porcentajeMillonesimas,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta)
    {
        RelacionId = relacionId;
        PersonaOrigenId = personaOrigenId;
        PersonaDestinoId = personaDestinoId;
        TipoRelacionId = tipoRelacionId;
        Grado = grado;
        PorcentajeMillonesimas = porcentajeMillonesimas;
        VigenteDesde = vigenteDesde;
        VigenteHasta = vigenteHasta;
    }

    /// <summary>Identificador único de la relación.</summary>
    public Guid RelacionId { get; }

    /// <summary>Persona origen vinculada.</summary>
    public Guid PersonaOrigenId { get; }

    /// <summary>Persona destino vinculada (distinta de origen).</summary>
    public Guid PersonaDestinoId { get; }

    /// <summary>Tipo de relación (<c>per_tipo_relacion.tipo_relacion_id</c>).</summary>
    public Guid TipoRelacionId { get; }

    /// <summary>Grado de parentesco o vínculo cuando aplica.</summary>
    public int? Grado { get; }

    /// <summary>Porcentaje de participación en millonésimas (<c>long</c>).</summary>
    public long? PorcentajeMillonesimas { get; }

    /// <summary>Inicio de vigencia de la relación.</summary>
    public DateOnly VigenteDesde { get; }

    /// <summary>Fecha de cierre de vigencia, o <c>null</c> si permanece abierta.</summary>
    public DateOnly? VigenteHasta { get; private set; }

    /// <summary>Crea una relación validando ausencia de auto-vínculo, grado, porcentaje y vigencia.</summary>
    public static Resultado<RelacionPersona> Crear(
        Guid relacionId,
        Guid personaOrigenId,
        Guid personaDestinoId,
        Guid tipoRelacionId,
        int? grado,
        long? porcentajeMillonesimas,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta = null)
    {
        if (relacionId == Guid.Empty || personaOrigenId == Guid.Empty || personaDestinoId == Guid.Empty || tipoRelacionId == Guid.Empty)
        {
            return Error.Funcional("E-PER-RELACION-ID", "Los identificadores de la relación de persona son obligatorios.");
        }

        if (personaOrigenId == personaDestinoId)
        {
            return Error.Funcional("E-PER-AUTORELACION", "Una persona no puede vincularse consigo misma.");
        }

        if (grado is < 0)
        {
            return Error.Funcional("E-PER-GRADO-INVALIDO", "El grado de vinculación no puede ser negativo.");
        }

        if (porcentajeMillonesimas is { } pct && (pct < 0 || pct > Tasa.CienPorCientoMillonesimas))
        {
            return Error.Funcional("E-PER-PORCENTAJE-INVALIDO", "El porcentaje de vinculación debe ubicarse entre 0 % y 100 %.");
        }

        if (vigenteDesde == default || vigenteHasta < vigenteDesde)
        {
            return Error.Funcional("E-PER-RELACION-VIGENCIA", "La fecha de cierre de la relación no puede ser anterior al inicio.");
        }

        return new RelacionPersona(
            relacionId,
            personaOrigenId,
            personaDestinoId,
            tipoRelacionId,
            grado,
            porcentajeMillonesimas,
            vigenteDesde,
            vigenteHasta);
    }

    /// <summary>Reconstruye una relación persistida desde base de datos.</summary>
    public static RelacionPersona Reconstruir(
        Guid relacionId,
        Guid personaOrigenId,
        Guid personaDestinoId,
        Guid tipoRelacionId,
        int? grado,
        long? porcentajeMillonesimas,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta) =>
        new(relacionId, personaOrigenId, personaDestinoId, tipoRelacionId, grado, porcentajeMillonesimas, vigenteDesde, vigenteHasta);

    /// <summary>Cierra la vigencia de la relación si aún estaba abierta (<c>E-DAT-004</c> si ya estaba cerrada).</summary>
    public Resultado CerrarVigencia(DateOnly fechaCierre)
    {
        if (VigenteHasta is not null)
        {
            return Error.Funcional(CodigosError.Dat004, "La vigencia de la relación ya estaba cerrada.");
        }

        if (fechaCierre < VigenteDesde)
        {
            return Error.Funcional("E-PER-RELACION-VIGENCIA", "La fecha de cierre no puede ser anterior al inicio.");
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
