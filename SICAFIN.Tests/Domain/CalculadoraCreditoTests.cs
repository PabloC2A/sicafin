using SICAFIN.Domain.Creditos.Eventos;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Productos;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Seguridad;
using System.Reflection;

namespace SICAFIN.Tests.Domain;

/// <summary>Tabla de amortización francesa: capital, cuota, tasa cero, montos pequeños y feriados.</summary>
public sealed class CalculadoraCreditoTests
{

    [Fact]
    public void CalculadoraCredito_TablaFrancesaMontoPequeno_CapitalCuotaNoSeVuelveNegativo()
    {
        var tabla = CalculadoraCredito.TablaFrancesa(1m, 0m, 36);

        Assert.Equal(36, tabla.Count);
        Assert.Equal(1m, tabla.Sum(c => c.Capital));
        Assert.All(tabla, c => Assert.True(c.Capital >= 0));
    }

    [Fact]
    public void TablaFrancesa_CapitalSumaMonto()
    {
        var tabla = CalculadoraCredito.TablaFrancesa(1200m, 18m, 12);

        Assert.Equal(12, tabla.Count);
        Assert.Equal(1200m, tabla.Sum(l => l.Capital));
        Assert.True(tabla.All(l => l.Total == tabla[0].Total || l.Numero == 12));
    }

    [Fact]
    public void CuotaMensual_TasaCero_RedondeaElEmpateAlPar()
    {
        // 10,05 / 2 = 5,025 y 10,15 / 2 = 5,075: el empate va al centavo par.
        Assert.Equal(5.02m, CalculadoraCredito.CuotaMensual(10.05m, 0m, 2));
        Assert.Equal(5.08m, CalculadoraCredito.CuotaMensual(10.15m, 0m, 2));
    }

    [Fact]
    public void TablaFrancesa_TasaCero_UltimaCuotaAbsorbeSinNegativos()
    {
        var tabla = CalculadoraCredito.TablaFrancesa(100m, 0m, 6);

        Assert.Equal(100m, tabla.Sum(l => l.Capital));
        Assert.All(tabla, l => Assert.Equal(0m, l.Interes));
    }

    [Fact]
    public void TablaFrancesaConVencimientos_SaltaFeriado()
    {
        var feriado = new DateOnly(2026, 2, 6);
        var lineas = CalculadoraCredito.TablaFrancesaConVencimientos(
            1200m, 12m, 3, new DateOnly(2026, 1, 6),
            fecha => fecha == feriado, trasladar: true);

        Assert.Equal(new DateOnly(2026, 2, 7), lineas[0].Vencimiento);
        // Sin traslado queda en feriado.
        var sin = CalculadoraCredito.TablaFrancesaConVencimientos(
            1200m, 12m, 3, new DateOnly(2026, 1, 6),
            fecha => fecha == feriado, trasladar: false);
        Assert.Equal(feriado, sin[0].Vencimiento);
    }

    [Theory]
    [InlineData(0, 12, 12)]
    [InlineData(-100, 12, 12)]
    [InlineData(1000, -1, 12)]
    [InlineData(1000, 12, 0)]
    [InlineData(1000, 12, -3)]
    public void CuotaMensual_ParametrosInvalidos_Lanza(decimal monto, decimal tasa, int cuotas)
    {
        Assert.Throws<DomainException>(() => CalculadoraCredito.CuotaMensual(monto, tasa, cuotas));
    }

    [Fact]
    public void TablaFrancesaConVencimientos_MasDe30InhabilesConsecutivos_DetieneTrasladoPorSeguridad()
    {
        var baseDate = new DateOnly(2026, 1, 10);
        var lineas = CalculadoraCredito.TablaFrancesaConVencimientos(
            300m, 12m, 1, baseDate, _ => true, trasladar: true);

        Assert.Single(lineas);
        Assert.Equal(baseDate.AddMonths(1).AddDays(30), lineas[0].Vencimiento);
    }
}
