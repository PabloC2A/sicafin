using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.PrevencionDeLavadoDeActivos;

/// <summary>Factor ponderado de la matriz de riesgo de prevención de lavado de activos.</summary>
public sealed class FactorRiesgo
{
    public const int LongitudMaximaDescripcion = 2000;

    /// <summary>Peso máximo de un factor de riesgo en millonésimas (100 % = 1 000 000).</summary>
    public const long PesoMaximoMillonesimas = Tasa.CienPorCientoMillonesimas;

    private FactorRiesgo(Guid factorId, DimensionFactorRiesgo dimension, string descripcion, Tasa peso, int metodologiaVersion)
    {
        FactorId = factorId;
        Dimension = dimension;
        Descripcion = descripcion;
        Peso = peso;
        MetodologiaVersion = metodologiaVersion;
    }

    public Guid FactorId { get; }

    public DimensionFactorRiesgo Dimension { get; }

    public string Descripcion { get; }

    public Tasa Peso { get; }

    public int MetodologiaVersion { get; }

    public static Resultado<FactorRiesgo> Crear(
        Guid factorId,
        DimensionFactorRiesgo dimension,
        string? descripcion,
        Tasa peso,
        int metodologiaVersion)
    {
        if (factorId == Guid.Empty)
        {
            return Error.Funcional("E-PLA-FACTOR-ID", "El identificador del factor de riesgo es obligatorio.");
        }

        if (!Enum.IsDefined(dimension))
        {
            return Error.Funcional("E-PLA-FACTOR-DIMENSION", "La dimensión del factor de riesgo no es válida.");
        }

        var descripcionValida = TextoObligatorio.Validar(
            descripcion, LongitudMaximaDescripcion, "E-PLA-FACTOR-DESCRIPCION", "la descripción del factor");
        if (descripcionValida.EsFallo)
        {
            return descripcionValida.Error;
        }

        if (peso.Millonesimas is <= 0 or > PesoMaximoMillonesimas)
        {
            return Error.Funcional("E-PLA-FACTOR-PESO", "El peso del factor debe ser mayor que cero y no superar el máximo admitido.");
        }

        return metodologiaVersion < 0
            ? Error.Funcional("E-PLA-FACTOR-METODOLOGIA", "La versión de la metodología no puede ser negativa.")
            : new FactorRiesgo(factorId, dimension, descripcionValida.Valor, peso, metodologiaVersion);
    }

    public string DimensionComoTexto() => Dimension.ToString().ToUpperInvariant();

    public static Resultado<DimensionFactorRiesgo> ParsearDimension(string? texto) =>
        Enum.GetValues<DimensionFactorRiesgo>()
            .Where(dimension => string.Equals(dimension.ToString(), texto?.Trim(), StringComparison.OrdinalIgnoreCase))
            .Select(dimension => (DimensionFactorRiesgo?)dimension)
            .FirstOrDefault() is { } encontrada
                ? encontrada
                : Error.Funcional("E-PLA-FACTOR-DIMENSION", "La dimensión del factor de riesgo no es válida.");
}
