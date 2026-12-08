using System.Globalization;
using System.Text.Json.Serialization;

namespace SICAFIN.Dominio.Comun;

/// <summary>
/// Tasa o porcentaje exacto almacenado en millonésimas enteras (<see cref="long"/>), por ejemplo
/// <c>50_000</c> representa <c>0.05</c> (<c>5 %</c>) (U-01 CA-2).
/// </summary>
public readonly record struct Tasa : IComparable<Tasa>
{
    /// <summary>Representación exacta del 100 % en millonésimas (<c>1_000_000</c>).</summary>
    public const long CienPorCientoMillonesimas = 1_000_000L;

    /// <summary>Tope técnico máximo de magnitud en millonésimas coherente con la persistencia.</summary>
    public const long MaximoMillonesimas = 999_999_999L;

    /// <summary>Tope técnico mínimo de magnitud en millonésimas coherente con la persistencia.</summary>
    public const long MinimoMillonesimas = -MaximoMillonesimas;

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

    /// <summary>Tasa equivalente a 100 % (1 000 000 millonésimas).</summary>
    public static Tasa CienPorCiento => new(CienPorCientoMillonesimas);

    /// <summary>Valor entero en millonésimas (<c>1_000_000</c> = 100 %).</summary>
    public long Millonesimas { get; }

    /// <summary>Construye la tasa directamente desde millonésimas enteras.</summary>
    public static Tasa DeMillonesimas(long millonesimas) => new(millonesimas);

    /// <summary>Crea una tasa validando su magnitud dentro del rango técnico admitido.</summary>
    public static Resultado<Tasa> Crear(long millonesimas, string codigoError = "E-COM-TASA-RANGO") =>
        millonesimas is < MinimoMillonesimas or > MaximoMillonesimas
            ? Error.Funcional(
                codigoError,
                $"La tasa excede el rango permitido ({MinimoMillonesimas} a {MaximoMillonesimas} millonésimas).")
            : new Tasa(millonesimas);

    /// <summary>Crea una tasa porcentual acotada al rango cerrado [0 %, 100 %].</summary>
    public static Resultado<Tasa> CrearPorcentajeAcotado(long millonesimas, string codigoError = "E-COM-TASA-PORCENTAJE") =>
        millonesimas is < 0 or > CienPorCientoMillonesimas
            ? Error.Funcional(
                codigoError,
                "El porcentaje debe ubicarse entre 0 % y 100 %.")
            : new Tasa(millonesimas);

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

    /// <summary>Valor absoluto de la tasa con verificación de desborde.</summary>
    public Tasa Abs() => new(Millonesimas < 0 ? checked(-Millonesimas) : Millonesimas);

    /// <summary>
    /// Convierte esta tasa nominal anual (TNA) a tasa efectiva anual (TEA) según la frecuencia de
    /// capitalización (<c>TEA = (1 + TNA / m)^m - 1</c>), redondeando <see cref="MidpointRounding.AwayFromZero"/>.
    /// </summary>
    public Resultado<Tasa> ANominalEfectivaAnual(int periodosPorAnio = 12)
    {
        if (periodosPorAnio <= 0)
        {
            return Error.Funcional(
                "E-COM-TASA-PERIODOS",
                "La cantidad de períodos de capitalización por año debe ser mayor que cero.");
        }

        if (Millonesimas < 0)
        {
            return Error.Funcional(
                "E-COM-TASA-NEGATIVA",
                "La tasa nominal anual no puede ser negativa para convertirse a tasa efectiva anual.");
        }

        if (Millonesimas == 0 || periodosPorAnio == 1)
        {
            return this;
        }

        try
        {
            var baseFactor = 1m + (AProporcion() / periodosPorAnio);
            var factorAnual = ElevarEntero(baseFactor, periodosPorAnio);
            var teaProporcion = factorAnual - 1m;
            return DeProporcion(teaProporcion);
        }
        catch (OverflowException)
        {
            return Error.Funcional(
                "E-COM-TASA-DESBORDE",
                "La conversión de tasa nominal anual a tasa efectiva anual excede el rango numérico permitido.");
        }
    }

    /// <summary>
    /// Convierte esta tasa efectiva anual (TEA) a tasa nominal anual (TNA) según la frecuencia de
    /// capitalización (<c>TNA = m * ((1 + TEA)^(1/m) - 1)</c>), usando convergencia en aritmética decimal exacta.
    /// </summary>
    public Resultado<Tasa> AEfectivaNominalAnual(int periodosPorAnio = 12)
    {
        if (periodosPorAnio <= 0)
        {
            return Error.Funcional(
                "E-COM-TASA-PERIODOS",
                "La cantidad de períodos de capitalización por año debe ser mayor que cero.");
        }

        if (Millonesimas < 0)
        {
            return Error.Funcional(
                "E-COM-TASA-NEGATIVA",
                "La tasa efectiva anual no puede ser negativa para convertirse a tasa nominal anual.");
        }

        if (Millonesimas == 0 || periodosPorAnio == 1)
        {
            return this;
        }

        try
        {
            var objetivo = 1m + AProporcion();
            var x = 1m + (AProporcion() / periodosPorAnio);
            for (var i = 0; i < 64; i++)
            {
                var potencia = ElevarEntero(x, periodosPorAnio - 1);
                var siguiente = (((periodosPorAnio - 1) * x) + (objetivo / potencia)) / periodosPorAnio;
                if (Math.Abs(siguiente - x) <= 0.000000000000000000000001m)
                {
                    x = siguiente;
                    break;
                }

                x = siguiente;
            }

            var tnaProporcion = periodosPorAnio * (x - 1m);
            return DeProporcion(tnaProporcion);
        }
        catch (OverflowException)
        {
            return Error.Funcional(
                "E-COM-TASA-DESBORDE",
                "La conversión de tasa efectiva anual a tasa nominal anual excede el rango numérico permitido.");
        }
    }

    /// <summary>Calcula la tasa periódica (<c>TNA / periodosPorAnio</c>) redondeada a millonésimas.</summary>
    public Resultado<Tasa> TasaPeriodica(int periodosPorAnio)
    {
        if (periodosPorAnio <= 0)
        {
            return Error.Funcional(
                "E-COM-TASA-PERIODOS",
                "La cantidad de períodos por año debe ser mayor que cero.");
        }

        var redondeado = Math.Round((decimal)Millonesimas / periodosPorAnio, 0, MidpointRounding.AwayFromZero);
        return new Tasa(checked((long)redondeado));
    }

    private static decimal ElevarEntero(decimal baseValor, int exponente)
    {
        var resultado = 1m;
        var factor = baseValor;
        var exp = exponente;
        while (exp > 0)
        {
            if ((exp & 1) == 1)
            {
                resultado = checked(resultado * factor);
            }

            exp >>= 1;
            if (exp > 0)
            {
                factor = checked(factor * factor);
            }
        }

        return resultado;
    }

    /// <inheritdoc />
    public int CompareTo(Tasa other) => Millonesimas.CompareTo(other.Millonesimas);

    /// <inheritdoc />
    public override string ToString() => APorcentaje().ToString("0.####", CultureInfo.InvariantCulture) + " %";

    public static Tasa operator +(Tasa izquierda, Tasa derecha) => new(checked(izquierda.Millonesimas + derecha.Millonesimas));

    public static Tasa operator -(Tasa izquierda, Tasa derecha) => new(checked(izquierda.Millonesimas - derecha.Millonesimas));

    public static Tasa operator -(Tasa valor) => new(checked(-valor.Millonesimas));

    public static bool operator <(Tasa izquierda, Tasa derecha) => izquierda.Millonesimas < derecha.Millonesimas;

    public static bool operator <=(Tasa izquierda, Tasa derecha) => izquierda.Millonesimas <= derecha.Millonesimas;

    public static bool operator >(Tasa izquierda, Tasa derecha) => izquierda.Millonesimas > derecha.Millonesimas;

    public static bool operator >=(Tasa izquierda, Tasa derecha) => izquierda.Millonesimas >= derecha.Millonesimas;
}
