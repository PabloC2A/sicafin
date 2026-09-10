using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// F-D2 Dinero: decimal puro + AwayFromZero, última cuota con interés
/// devengado y validación de 2 decimales en todas las fábricas de dinero.
/// </summary>
public sealed class FD2DineroTests
{
    [Fact]
    public void CuotaMensual_TasaCero_RedondeaHaciaArriba()
    {
        Assert.Equal(5.03m, CalculadoraCredito.CuotaMensual(10.05m, 0m, 2));
    }

    [Fact]
    public void TablaFrancesa_CapitalSumaMontoEInteresNuncaNegativo()
    {
        var tabla = CalculadoraCredito.TablaFrancesa(1200m, 18m, 12);

        Assert.Equal(12, tabla.Count);
        Assert.Equal(1200m, tabla.Sum(l => l.Capital));
        Assert.All(tabla, l => Assert.True(l.Interes >= 0m));
        Assert.All(tabla, l => Assert.True(l.Capital >= 0m));
    }

    [Fact]
    public void TablaFrancesa_TasaCero_UltimaCuotaAbsorbeSinNegativos()
    {
        var tabla = CalculadoraCredito.TablaFrancesa(100m, 0m, 6);

        Assert.Equal(100m, tabla.Sum(l => l.Capital));
        Assert.All(tabla, l => Assert.Equal(0m, l.Interes));
    }

    [Fact]
    public void InteresPeriodo_PuntoMedio_RedondeaHaciaArriba()
    {
        Assert.Equal(0.01m, CalculadoraInteres.InteresPeriodo(36.50m, 1m, 5));
    }

    [Fact]
    public void Partida_TresDecimales_Lanza()
    {
        Assert.Throws<DomainException>(() => new Partida("1.1.01.05.05", 100.001m, 0m));
    }

    [Fact]
    public void Solicitar_TasaTresDecimales_Lanza()
    {
        Assert.Throws<DomainException>(() => Credito.Solicitar("CRE-01-000001",
            Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), null,
            18.125m, 6m, 100m, 5000m, 24, false, 1200m, 12, new DateOnly(2026, 1, 5)));
    }

    [Fact]
    public void Money_MultiplicarDividirNegativo_Lanza()
    {
        Assert.Throws<DomainException>(() => Money.De(10m).Multiplicar(-1m));
        Assert.Throws<DomainException>(() => Money.De(10m).Dividir(-2m));
    }

    [Fact]
    public void Aporte_NominalTresDecimales_Lanza()
    {
        Assert.Throws<DomainException>(() => CuentaAporte.Abrir("APO-01-000001",
            Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(),
            10.001m, new DateOnly(2026, 1, 5)));
    }

    [Fact]
    public void Producto_SaldoMinimoYCoberturaTresDecimales_Lanzan()
    {
        Assert.Throws<DomainException>(() => ProductoAhorro.Crear("Vista",
            TipoProductoAhorro.Vista, 2m, saldoMinimoApertura: 5.001m));
        Assert.Throws<DomainException>(() => ProductoCredito.Crear("Consumo",
            18m, 100m, 5000m, 24, coberturaMinimaPorcentaje: 120.005m));
    }
}
