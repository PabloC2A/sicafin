using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.Institucion;


namespace SICAFIN.Dominio.PrevencionLavado;

/// <summary>Declaración de persona expuesta políticamente (<c>pla_declaracion_pep</c>; <c>SCRUM-44</c>).</summary>
public sealed class DeclaracionPep
{
    public const int LongitudMaximaTexto = 200;
    public const int LongitudMaximaOrigenPatrimonio = 2000;

    private DeclaracionPep(
        Guid pepId,
        Guid personaId,
        string categoria,
        string cargo,
        string institucion,
        Guid? aprobadoPor,
        string origenPatrimonio,
        DateOnly desde,
        DateOnly? hasta,
        string relacionados)
    {
        PepId = pepId;
        PersonaId = personaId;
        Categoria = categoria;
        Cargo = cargo;
        Institucion = institucion;
        AprobadoPor = aprobadoPor;
        OrigenPatrimonio = origenPatrimonio;
        Desde = desde;
        Hasta = hasta;
        Relacionados = relacionados;
    }

    public Guid PepId { get; }

    public Guid PersonaId { get; }

    public string Categoria { get; }

    public string Cargo { get; }

    public string Institucion { get; }

    public Guid? AprobadoPor { get; }

    public string OrigenPatrimonio { get; }

    public DateOnly Desde { get; }

    public DateOnly? Hasta { get; }

    public string Relacionados { get; }

    public static Resultado<DeclaracionPep> Crear(
        Guid pepId,
        Guid personaId,
        string? categoria,
        string? cargo,
        string? institucion,
        Guid? aprobadoPor,
        string? origenPatrimonio,
        DateOnly desde,
        DateOnly? hasta,
        string? relacionados)
    {
        if (pepId == Guid.Empty || personaId == Guid.Empty || aprobadoPor == Guid.Empty)
        {
            return Error.Funcional(
                "E-PLA-PEP-DATOS",
                "Los identificadores de la declaración PEP no son válidos.");
        }

        var categoriaNormalizada = categoria?.Trim().ToUpperInvariant() ?? string.Empty;
        if (categoriaNormalizada is not ("PEP_NACIONAL" or "PEP_EXTRANJERO" or "INTENSIFICADA"))
        {
            return Error.Funcional(
                "E-PLA-PEP-CATEGORIA",
                "La categoría PEP debe ser PEP_NACIONAL, PEP_EXTRANJERO o INTENSIFICADA.");
        }

        var cargoValido = TextoObligatorio.Validar(cargo, LongitudMaximaTexto, "E-PLA-PEP-CARGO", "el cargo PEP");
        if (cargoValido.EsFallo)
        {
            return cargoValido.Error;
        }

        var institucionValida = TextoObligatorio.Validar(
            institucion, LongitudMaximaTexto, "E-PLA-PEP-INSTITUCION", "la institución PEP");
        if (institucionValida.EsFallo)
        {
            return institucionValida.Error;
        }

        var origenValido = TextoObligatorio.Validar(
            origenPatrimonio, LongitudMaximaOrigenPatrimonio, "E-PLA-PEP-ORIGEN", "el origen del patrimonio");
        if (origenValido.EsFallo)
        {
            return origenValido.Error;
        }

        var relacionadosValido = TextoObligatorio.Validar(
            relacionados, LongitudMaximaTexto, "E-PLA-PEP-RELACIONADOS", "los relacionados PEP");
        if (relacionadosValido.EsFallo)
        {
            return relacionadosValido.Error;
        }

        if (desde == default || (hasta is not null && hasta.Value < desde))
        {
            return Error.Funcional(
                "E-PLA-PEP-VIGENCIA",
                "Las fechas de vigencia de la declaración PEP no son válidas.");
        }

        return new DeclaracionPep(
            pepId,
            personaId,
            categoriaNormalizada,
            cargoValido.Valor,
            institucionValida.Valor,
            aprobadoPor,
            origenValido.Valor,
            desde,
            hasta,
            relacionadosValido.Valor);
    }
}
