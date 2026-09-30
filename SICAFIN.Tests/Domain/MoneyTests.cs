using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Domain;

public class MoneyTests
{
    [Fact]
    public void De_CreaMoneyConMontoPositivo()
    {
        var money = Money.De(100.50m);

        Assert.Equal(100.50m, money.Monto);
        Assert.Equal("USD", money.Moneda);
    }

    [Fact]
    public void De_RedondeaADosDecimales()
    {
        var money = Money.De(100.555m);

        Assert.Equal(100.56m, money.Monto);
    }

    [Fact]
    public void De_LanzaExcepcionConMontoNegativo()
    {
        Assert.Throws<DomainException>(() => Money.De(-1m));
    }

    [Fact]
    public void Cero_TieneMontoCero()
    {
        Assert.True(Money.Cero.EsCero);
        Assert.Equal(0m, Money.Cero.Monto);
    }

    [Fact]
    public void Sumar_Correctamente()
    {
        var a = Money.De(10.50m);
        var b = Money.De(20.30m);

        var resultado = a.Sumar(b);

        Assert.Equal(30.80m, resultado.Monto);
    }

    [Fact]
    public void Restar_Correctamente()
    {
        var a = Money.De(50m);
        var b = Money.De(20m);

        var resultado = a.Restar(b);

        Assert.Equal(30m, resultado.Monto);
    }

    [Fact]
    public void Restar_LanzaExcepcionSiResultadoNegativo()
    {
        var a = Money.De(10m);
        var b = Money.De(20m);

        Assert.Throws<DomainException>(() => a.Restar(b));
    }

    [Fact]
    public void Multiplicar_Correctamente()
    {
        var money = Money.De(10m);

        var resultado = money.Multiplicar(3.5m);

        Assert.Equal(35m, resultado.Monto);
    }

    [Fact]
    public void Dividir_Correctamente()
    {
        var money = Money.De(100m);

        var resultado = money.Dividir(3);

        Assert.Equal(33.33m, resultado.Monto);
    }

    [Fact]
    public void Dividir_LanzaExcepcionPorCero()
    {
        var money = Money.De(100m);

        Assert.Throws<DomainException>(() => money.Dividir(0));
    }

    [Fact]
    public void Igualdad_PorValor()
    {
        var a = Money.De(100m);
        var b = Money.De(100m);

        Assert.Equal(a, b);
        Assert.True(a == b);
    }

    [Fact]
    public void Comparacion_EsMayorQue()
    {
        var mayor = Money.De(200m);
        var menor = Money.De(100m);

        Assert.True(mayor.EsMayorQue(menor));
        Assert.False(menor.EsMayorQue(mayor));
    }

    [Fact]
    public void MultiplicarDividir_NegativoLanzaExcepcion()
    {
        Assert.Throws<DomainException>(() => Money.De(10m).Multiplicar(-1m));
        Assert.Throws<DomainException>(() => Money.De(10m).Dividir(-2m));
    }
}
