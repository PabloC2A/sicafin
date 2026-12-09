using FsCheck.Xunit;
using SICAFIN.Dominio.Comun;


namespace SICAFIN.Pruebas.Dominio.Comun;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "U-01")]
public sealed class DineroPruebas
{
    [Fact]
    [Trait("Criterio", "U-01/CA-2")]
    public void DeCentavos_PreservaElEnteroSinRedondeo()
    {
        var monto = Dinero.DeCentavos(123_456);

        Assert.Equal(123_456L, monto.Centavos);
        Assert.Equal(1234.56m, monto.ADolares());
    }

    [Theory]
    [InlineData("0.005", 1L)]
    [InlineData("-0.005", -1L)]
    [InlineData("1.005", 101L)]
    [InlineData("1.015", 102L)]
    [InlineData("2.505", 251L)]
    [Trait("Criterio", "U-01/CA-2")]
    public void DeDolares_RedondeaMitadAlejandoDeCero(string dolaresTexto, long centavosEsperados)
    {
        var dolares = decimal.Parse(dolaresTexto, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal(centavosEsperados, Dinero.DeDolares(dolares).Centavos);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-2")]
    public void AplicarTasa_RedondeaMillonesimasConAwayFromZero()
    {
        var capital = Dinero.DeCentavos(105); // USD 1.05
        var tasa = Tasa.DePorcentaje(5m);    // 50_000 millonésimas (0.05) -> 5.25 centavos -> 5
        var mitad = Dinero.DeCentavos(50);   // USD 0.50 * 0.05 = 2.5 centavos -> 3

        Assert.Equal(5L, capital.AplicarTasa(tasa).Centavos);
        Assert.Equal(3L, mitad.AplicarTasa(tasa).Centavos);
        Assert.Equal(-3L, (-mitad).AplicarTasa(tasa).Centavos);
    }

    [Theory]
    [InlineData(9L, "0.9444444444444444444444444444", 8L)]
    [InlineData(-9L, "0.9444444444444444444444444444", -8L)]
    [InlineData(9L, "-0.9444444444444444444444444444", -8L)]
    [InlineData(-9L, "-0.9444444444444444444444444444", 8L)]
    [InlineData(1L, "0.5", 1L)]
    [InlineData(-1L, "0.5", -1L)]
    [InlineData(1L, "-0.5", -1L)]
    [InlineData(-1L, "-0.5", 1L)]
    [InlineData(5L, "0.5", 3L)]
    [InlineData(-5L, "0.5", -3L)]
    [InlineData(0L, "0.9444444444444444444444444444", 0L)]
    [InlineData(9L, "0", 0L)]
    [InlineData(9L, "-0.0", 0L)]
    [Trait("Criterio", "U-01/CA-2")]
    public void Multiplicar_RacionalExactoSinDobleRedondeo_RedondeaAwayFromZero(
        long centavos,
        string factorTexto,
        long esperado)
    {
        var factor = decimal.Parse(factorTexto, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal(esperado, Dinero.DeCentavos(centavos).Multiplicar(factor).Centavos);
    }

    [Theory]
    [InlineData(1L, "2.0000000000000000000000000001", 0L)]
    [InlineData(-1L, "2.0000000000000000000000000001", 0L)]
    [InlineData(1L, "-2.0000000000000000000000000001", 0L)]
    [InlineData(-1L, "-2.0000000000000000000000000001", 0L)]
    [InlineData(1L, "2", 1L)]
    [InlineData(-1L, "2", -1L)]
    [InlineData(1L, "-2", -1L)]
    [InlineData(-1L, "-2", 1L)]
    [InlineData(3L, "2", 2L)]
    [InlineData(-3L, "2", -2L)]
    [InlineData(0L, "2.0000000000000000000000000001", 0L)]
    [Trait("Criterio", "U-01/CA-2")]
    public void Dividir_RacionalExactoSinDobleRedondeo_RedondeaAwayFromZero(
        long centavos,
        string divisorTexto,
        long esperado)
    {
        var divisor = decimal.Parse(divisorTexto, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal(esperado, Dinero.DeCentavos(centavos).Dividir(divisor).Centavos);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-2")]
    public void MultiplicarYDividir_CasosBordeYDesbordamiento_SeControlanExactamente()
    {
        Assert.Throws<DivideByZeroException>(() => Dinero.DeCentavos(100).Dividir(0m));
        Assert.Throws<DivideByZeroException>(() => Dinero.Cero.Dividir(0m));

        Assert.Throws<OverflowException>(() => Dinero.DeCentavos(long.MaxValue).Multiplicar(2m));
        Assert.Throws<OverflowException>(() => Dinero.DeCentavos(long.MinValue).Multiplicar(-1m));
        Assert.Throws<OverflowException>(() => Dinero.DeCentavos(1).Dividir(0.0000000000000000000000000001m));

        Assert.Equal(long.MinValue, Dinero.DeCentavos(long.MinValue).Multiplicar(1m).Centavos);
        Assert.Equal(long.MinValue, Dinero.DeCentavos(long.MinValue).Dividir(1m).Centavos);
        Assert.Equal(0L, Dinero.DeCentavos(long.MaxValue).Dividir(decimal.MaxValue).Centavos);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-2")]
    public void Tasa_AlmacenaMillonesimasExactasDesdePorcentajeProporcionYCentesimas()
    {
        Assert.Equal(50_000L, Tasa.DePorcentaje(5m).Millonesimas);
        Assert.Equal(50_000L, Tasa.DeProporcion(0.05m).Millonesimas);
        Assert.Equal(50_000L, Tasa.DeCentesimasDePorcentaje(500).Millonesimas);
        Assert.Equal(5m, Tasa.DeMillonesimas(50_000).APorcentaje());
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-2")]
    public void Aritmetica_LanzaOverflowAlSuperarLimitesDeLong()
    {
        var maximo = Dinero.DeCentavos(long.MaxValue);
        var minimo = Dinero.DeCentavos(long.MinValue);

        Assert.Throws<OverflowException>(() => maximo + Dinero.DeCentavos(1));
        Assert.Throws<OverflowException>(() => minimo - Dinero.DeCentavos(1));
        Assert.Throws<OverflowException>(() => -minimo);
        Assert.Throws<OverflowException>(() => Dinero.DeDolares(decimal.MaxValue));
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-2")]
    public void DineroYTasa_NoContienenCamposNiPropiedadesDePuntoFlotante()
    {
        var campos = typeof(Dinero).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)
            .Concat(typeof(Tasa).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public));

        Assert.DoesNotContain(campos, c => c.FieldType == typeof(float) || c.FieldType == typeof(double));
    }

    [Property]
    [Trait("Criterio", "U-01/CA-2")]
    public bool SumaYRestaDeCentavos_SonExactasEInvertibles(int a, int b)
    {
        var da = Dinero.DeCentavos(a);
        var db = Dinero.DeCentavos(b);
        return da + db == db + da && (da + db) - db == da;
    }

    [Property]
    [Trait("Criterio", "U-01/CA-2")]
    public bool Redondeo_PreservaSimetriaRespectoACero(int milavos)
    {
        var d = milavos / 1000m;
        return Dinero.DeDolares(-d).Centavos == -Dinero.DeDolares(d).Centavos;
    }
}
