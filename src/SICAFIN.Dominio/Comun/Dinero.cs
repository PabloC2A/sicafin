using System.Buffers.Binary;
using System.Globalization;
using System.Numerics;
using System.Text.Json.Serialization;

namespace SICAFIN.Dominio.Comun;

/// <summary>
/// Valor monetario exacto almacenado en centavos enteros (<see cref="long"/>). Todo redondeo desde
/// expresiones decimales o tasas aplica <see cref="MidpointRounding.AwayFromZero"/> (U-01 CA-2).
/// </summary>
public readonly record struct Dinero : IComparable<Dinero>
{
    private const decimal CentavosPorDolar = 100m;
    private const decimal MillonesimasPorUnidad = 1_000_000m;
    private static readonly BigInteger[] PotenciasDe10 = CrearPotenciasDe10();

    /// <summary>Inicializa un monto exacto a partir de centavos.</summary>
    [JsonConstructor]
    public Dinero(long centavos)
    {
        Centavos = centavos;
    }

    /// <summary>Monto cero (0 centavos).</summary>
    public static Dinero Cero => new(0);

    /// <summary>Cantidad exacta en centavos.</summary>
    public long Centavos { get; }

    /// <summary>Construye un monto entero directamente desde centavos sin redondeo adicional.</summary>
    public static Dinero DeCentavos(long centavos) => new(centavos);

    /// <summary>Convierte dólares decimales a centavos redondeando con <see cref="MidpointRounding.AwayFromZero"/>.</summary>
    public static Dinero DeDolares(decimal dolares)
    {
        var redondeado = Math.Round(checked(dolares * CentavosPorDolar), 0, MidpointRounding.AwayFromZero);
        return new(checked((long)redondeado));
    }

    /// <summary>Convierte centavos a representación decimal en dólares solo para presentación o cálculo intermedio.</summary>
    public decimal ADolares() => Centavos / CentavosPorDolar;

    /// <summary>Suma exacta con verificación de desborde.</summary>
    public Dinero Sumar(Dinero otro) => new(checked(Centavos + otro.Centavos));

    /// <summary>Resta exacta con verificación de desborde.</summary>
    public Dinero Restar(Dinero otro) => new(checked(Centavos - otro.Centavos));

    /// <summary>Opuesto aritmético con verificación de desborde.</summary>
    public Dinero Negar() => new(checked(-Centavos));

    /// <summary>Valor absoluto con verificación de desborde.</summary>
    public Dinero Abs() => new(Centavos < 0 ? checked(-Centavos) : Centavos);

    /// <summary>Aplica una tasa en millonésimas y redondea al centavo con <see cref="MidpointRounding.AwayFromZero"/>.</summary>
    public Dinero AplicarTasa(Tasa tasa)
    {
        var producto = checked((decimal)Centavos * tasa.Millonesimas);
        var redondeado = Math.Round(producto / MillonesimasPorUnidad, 0, MidpointRounding.AwayFromZero);
        return new(checked((long)redondeado));
    }

    /// <summary>Multiplica por un factor decimal exacto redondeando al centavo con <see cref="MidpointRounding.AwayFromZero"/>.</summary>
    public Dinero Multiplicar(decimal factor)
    {
        if (Centavos == 0 || factor == 0m)
        {
            return Cero;
        }

        var (mantisaAbs, escala, factorNegativo) = DescomponerDecimal(factor);
        var numeradorAbs = BigInteger.Abs(new BigInteger(Centavos)) * mantisaAbs;
        var denominadorAbs = PotenciasDe10[escala];
        var esNegativo = (Centavos < 0) ^ factorNegativo;
        return RedondearRacionalAwayFromZero(numeradorAbs, denominadorAbs, esNegativo);
    }

    /// <summary>Divide por un divisor decimal exacto distinto de cero redondeando con <see cref="MidpointRounding.AwayFromZero"/>.</summary>
    public Dinero Dividir(decimal divisor)
    {
        if (divisor == 0m)
        {
            throw new DivideByZeroException("El divisor monetario no puede ser cero.");
        }

        if (Centavos == 0)
        {
            return Cero;
        }

        var (mantisaAbs, escala, divisorNegativo) = DescomponerDecimal(divisor);
        var numeradorAbs = BigInteger.Abs(new BigInteger(Centavos)) * PotenciasDe10[escala];
        var denominadorAbs = mantisaAbs;
        var esNegativo = (Centavos < 0) ^ divisorNegativo;
        return RedondearRacionalAwayFromZero(numeradorAbs, denominadorAbs, esNegativo);
    }

    private static BigInteger[] CrearPotenciasDe10()
    {
        var potencias = new BigInteger[29];
        var actual = BigInteger.One;
        for (var i = 0; i < potencias.Length; i++)
        {
            potencias[i] = actual;
            actual *= 10;
        }

        return potencias;
    }

    private static (BigInteger MantisaAbs, int Escala, bool EsNegativo) DescomponerDecimal(decimal valor)
    {
        Span<int> bits = stackalloc int[4];
        decimal.GetBits(valor, bits);
        Span<byte> bytes = stackalloc byte[12];
        BinaryPrimitives.WriteInt32LittleEndian(bytes[..4], bits[0]);
        BinaryPrimitives.WriteInt32LittleEndian(bytes[4..8], bits[1]);
        BinaryPrimitives.WriteInt32LittleEndian(bytes[8..12], bits[2]);
        var mantisaAbs = new BigInteger(bytes, isUnsigned: true, isBigEndian: false);
        return (mantisaAbs, valor.Scale, bits[3] < 0);
    }

    private static Dinero RedondearRacionalAwayFromZero(
        BigInteger numeradorAbs,
        BigInteger denominadorAbs,
        bool esNegativo)
    {
        var (cociente, residuo) = BigInteger.DivRem(numeradorAbs, denominadorAbs);
        if ((residuo << 1) >= denominadorAbs)
        {
            cociente += BigInteger.One;
        }

        var resultado = esNegativo ? -cociente : cociente;
        return new(checked((long)resultado));
    }

    /// <inheritdoc />
    public int CompareTo(Dinero other) => Centavos.CompareTo(other.Centavos);

    /// <inheritdoc />
    public override string ToString() => ADolares().ToString("N2", CultureInfo.InvariantCulture);

    public static Dinero operator +(Dinero izquierda, Dinero derecha) => izquierda.Sumar(derecha);

    public static Dinero operator -(Dinero izquierda, Dinero derecha) => izquierda.Restar(derecha);

    public static Dinero operator -(Dinero valor) => valor.Negar();

    public static bool operator <(Dinero izquierda, Dinero derecha) => izquierda.Centavos < derecha.Centavos;

    public static bool operator <=(Dinero izquierda, Dinero derecha) => izquierda.Centavos <= derecha.Centavos;

    public static bool operator >(Dinero izquierda, Dinero derecha) => izquierda.Centavos > derecha.Centavos;

    public static bool operator >=(Dinero izquierda, Dinero derecha) => izquierda.Centavos >= derecha.Centavos;
}
