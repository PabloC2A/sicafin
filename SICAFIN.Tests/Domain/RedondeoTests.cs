using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// El redondeo del sistema es bancario (<c>MidpointRounding.ToEven</c>): el empate va al centavo par. Estas pruebas fijan el modo en
/// cada cálculo que redondea. Que nadie elija un modo propio lo vigila <c>ModoDeRedondeoTests</c>.
/// </summary>
public sealed class RedondeoTests
{
    [Theory]
    [InlineData("0.125", "0.12")]   // empate: el 2 es par
    [InlineData("0.135", "0.14")]   // empate: el 3 es impar, sube al 4
    [InlineData("0.145", "0.14")]
    [InlineData("0.155", "0.16")]
    [InlineData("2.675", "2.68")]
    [InlineData("1.005", "1.00")]
    [InlineData("-0.125", "-0.12")] // el signo no cambia el empate
    [InlineData("-0.135", "-0.14")]
    [InlineData("0.1249", "0.12")]  // sin empate redondea al más cercano
    [InlineData("0.1251", "0.13")]
    public void ADosDecimales_LosEmpatesVanAlCentavoPar(string valor, string esperado)
    {
        Assert.Equal(Decimal(esperado), Redondeo.ADosDecimales(Decimal(valor)));
    }

    [Fact]
    public void CuotaSinInteres_RedondeaElEmpateAlPar()
    {
        // 1,25 en 10 cuotas = 0,125 y 1,35 = 0,135.
        Assert.Equal(0.12m, CalculadoraCredito.CuotaMensual(1.25m, 0m, 10));
        Assert.Equal(0.14m, CalculadoraCredito.CuotaMensual(1.35m, 0m, 10));
    }

    [Fact]
    public void ProvisionDeCartera_RedondeaElEmpateAlPar()
    {
        var par = ProvisionCartera.Crear(new DateOnly(2026, 10, 31), Guid.CreateVersion7(), "A1", 12.50m, 1m, 0.12m);
        var impar = ProvisionCartera.Crear(new DateOnly(2026, 10, 31), Guid.CreateVersion7(), "A1", 13.50m, 1m, 0.14m);

        Assert.Equal(0.12m, par.Monto);
        Assert.Equal(0.14m, impar.Monto);
    }

    private static decimal Decimal(string valor) =>
        decimal.Parse(valor, System.Globalization.CultureInfo.InvariantCulture);
}
