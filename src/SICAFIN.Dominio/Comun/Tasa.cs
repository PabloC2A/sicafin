using System.Globalization;
using System.Text.Json.Serialization;

namespace SICAFIN.Dominio.Comun;

/// <summary>
/// Tasa o porcentaje exacto almacenado en millonésimas enteras (<see cref="long"/>), por ejemplo
/// <c>50_000</c> representa <c>0.05</c> (<c>5 %</c>) (U-01 CA-2).
/// </summary>
public readonly record struct Tasa : IComparable<Tasa>
{
    private const decimal MillonesimasPorUnidad = 1_000_000m;
    private const decimal MillonesimasPorPorcentaje = 10_000m;
    private const long MillonesimasPorCentesimaPorcentaje = 100L;

    /// <summary>Inicializa una tasa exacta a partir de millonésimas.</summary>
    [JsonConstructor]
    public Tasa(long millonesimas)
    {
        Millonesimas = millonesimas;
    }

    /// <summary>Tasa cero (0 millonésimas).</summary>
    public static Tasa Cero => new(0);

    /// <summary>Valor entero en millonésimas (<c>1_000_000</c> = 100 %).</summary>
    public long Millonesimas { get; }

    /// <summary>Construye la tasa directamente desde millonésimas enteras.</summary>
    public static Tasa DeMillonesimas(long millonesimas) => new(millonesimas);

    /// <summary>Convierte una proporción decimal (por ejemplo <c>0.125m</c> = 12.5 %) a millonésimas.</summary>
    public static Tasa DeProporcion(decimal proporcion)
    {
        var redondeado = Math.Round(checked(proporcion * MillonesimasPorUnidad), 0, MidpointRounding.AwayFromZero);
        return new(checked((long)redondeado));
    }

    /// <summary>Convierte un porcentaje decimal (por ejemplo <c>12.5m</c> = 12.5 %) a millonésimas.</summary>
    public static Tasa DePorcentaje(decimal porcentaje)
    {
        var redondeado = Math.Round(checked(porcentaje * MillonesimasPorPorcentaje), 0, MidpointRounding.AwayFromZero);
        return new(checked((long)redondeado));
    }

    /// <summary>
    /// Convierte centésimas de porcentaje (escala <c>PORCENTAJE_CENTESIMAS</c> de
    /// <c>reg_parametro_normativo</c>, donde <c>500</c> equivale a <c>5 %</c>) a millonésimas.
    /// </summary>
    public static Tasa DeCentesimasDePorcentaje(long centesimas) => new(checked(centesimas * MillonesimasPorCentesimaPorcentaje));

    /// <summary>Convierte a proporción decimal (1 = 100 %).</summary>
    public decimal AProporcion() => Millonesimas / MillonesimasPorUnidad;

    /// <summary>Convierte a porcentaje decimal (100 = 100 %).</summary>
    public decimal APorcentaje() => Millonesimas / MillonesimasPorPorcentaje;

    /// <inheritdoc />
    public int CompareTo(Tasa other) => Millonesimas.CompareTo(other.Millonesimas);

    /// <inheritdoc />
    public override string ToString() => APorcentaje().ToString("0.####", CultureInfo.InvariantCulture) + " %";

    public static Tasa operator +(Tasa izquierda, Tasa derecha) => new(checked(izquierda.Millonesimas + derecha.Millonesimas));

    public static Tasa operator -(Tasa izquierda, Tasa derecha) => new(checked(izquierda.Millonesimas - derecha.Millonesimas));

    public static bool operator <(Tasa izquierda, Tasa derecha) => izquierda.Millonesimas < derecha.Millonesimas;

    public static bool operator <=(Tasa izquierda, Tasa derecha) => izquierda.Millonesimas <= derecha.Millonesimas;

    public static bool operator >(Tasa izquierda, Tasa derecha) => izquierda.Millonesimas > derecha.Millonesimas;

    public static bool operator >=(Tasa izquierda, Tasa derecha) => izquierda.Millonesimas >= derecha.Millonesimas;
}
