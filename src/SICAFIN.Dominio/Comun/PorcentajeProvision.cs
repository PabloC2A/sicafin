namespace SICAFIN.Dominio.Comun;

/// <summary>
/// Porcentaje normativo de provisión y calificación de cartera expresado en millonésimas de
/// porcentaje (<c>100_000_000 = 100 %</c>, <c>1_000_000 = 1 %</c>), tipado de forma independiente
/// respecto a <see cref="Tasa"/> (<c>1_000_000 = 100 %</c>) para impedir errores silenciosos de
/// escala 100× en tiempo de compilación.
/// </summary>
public readonly record struct PorcentajeProvision : IComparable<PorcentajeProvision>
{
    private const string CodigoRango = "E-COM-PORCENTAJE-RANGO";

    [System.Text.Json.Serialization.JsonConstructor]
    public PorcentajeProvision(long millonesimasPorcentaje)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(millonesimasPorcentaje);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(millonesimasPorcentaje, CienPorCiento);
        MillonesimasPorcentaje = millonesimasPorcentaje;
    }

    public long MillonesimasPorcentaje { get; }

    public int CompareTo(PorcentajeProvision other) => MillonesimasPorcentaje.CompareTo(other.MillonesimasPorcentaje);

    public static bool operator <(PorcentajeProvision a, PorcentajeProvision b) => a.CompareTo(b) < 0;
    public static bool operator >(PorcentajeProvision a, PorcentajeProvision b) => a.CompareTo(b) > 0;
    public static bool operator <=(PorcentajeProvision a, PorcentajeProvision b) => a.CompareTo(b) <= 0;
    public static bool operator >=(PorcentajeProvision a, PorcentajeProvision b) => a.CompareTo(b) >= 0;

    public override string ToString() =>
        (MillonesimasPorcentaje / 1_000_000m).ToString("0.######", System.Globalization.CultureInfo.InvariantCulture) + " %";

    /// <summary>Valor exacto que representa 0 %.</summary>
    public static PorcentajeProvision Cero => new(0L);

    /// <summary>Valor exacto que representa 100 % (<c>100_000_000</c> millonésimas de porcentaje).</summary>
    public const long CienPorCiento = 100_000_000L;

    /// <summary>Crea un porcentaje de provisión validando el rango regulatorio <c>[0, 100 %]</c>.</summary>
    public static Resultado<PorcentajeProvision> Crear(long millonesimasPorcentaje)
    {
        if (millonesimasPorcentaje is < 0 or > CienPorCiento)
        {
            return Error.Funcional(
                CodigoRango,
                "El porcentaje de provisión debe encontrarse entre 0 % y 100 %.");
        }

        return new PorcentajeProvision(millonesimasPorcentaje);
    }

    /// <summary>Convierte explícitamente una <see cref="Tasa"/> (<c>10^6 = 100 %</c>) a escala de provisión (<c>10^8 = 100 %</c>).</summary>
    public static Resultado<PorcentajeProvision> DesdeTasa(Tasa tasa)
    {
        if (tasa.Millonesimas is < 0 or > Tasa.CienPorCientoMillonesimas)
        {
            return Error.Funcional(
                CodigoRango,
                "La tasa de provisión debe encontrarse entre 0 % y 100 %.");
        }

        return new PorcentajeProvision(checked(tasa.Millonesimas * 100L));
    }

    /// <summary>Aplica este porcentaje a un monto exacto con redondeo mitad hacia afuera.</summary>
    public Dinero AplicarA(Dinero baseMonto)
    {
        if (baseMonto.Centavos == 0 || MillonesimasPorcentaje == 0)
        {
            return Dinero.Cero;
        }

        Int128 numerador = (Int128)baseMonto.Centavos * MillonesimasPorcentaje;
        Int128 mitad = CienPorCiento / 2;
        Int128 redondeado = numerador >= 0
            ? (numerador + mitad) / CienPorCiento
            : (numerador - mitad) / CienPorCiento;
        return Dinero.DeCentavos(checked((long)redondeado));
    }
}
