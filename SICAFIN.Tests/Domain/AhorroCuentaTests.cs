using SICAFIN.Domain.Ahorros;

namespace SICAFIN.Tests.Domain;

public sealed class AhorroCuentaTests
{
    private static readonly Guid ClienteId = Guid.CreateVersion7();
    private static readonly Guid ProductoId = Guid.CreateVersion7();
    private static readonly Guid SucursalId = Guid.CreateVersion7();

    private static CuentaAhorro Abrir() =>
        CuentaAhorro.Abrir("AHO-01-000001", ClienteId, ProductoId, SucursalId, 2.5m, new DateOnly(2026, 1, 1));

    [Fact]
    public void DepositarRetirar_MuevenSaldo()
    {
        var cuenta = Abrir();
        cuenta.Depositar(100m, "CAJERO1");
        cuenta.Retirar(30m, "CAJERO1");

        Assert.Equal(70m, cuenta.Saldo);
        Assert.Equal(2, cuenta.Movimientos.Count);
    }

    [Fact]
    public void Retirar_SinSaldo_Lanza()
    {
        var cuenta = Abrir();

        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            cuenta.Retirar(10m, "CAJERO1"));
    }

    [Fact]
    public void Cerrar_ConSaldo_Lanza()
    {
        var cuenta = Abrir();
        cuenta.Depositar(10m, "CAJERO1");

        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            cuenta.Cerrar("CAJERO1"));
    }

    [Fact]
    public void AplicarInteres_CorteAnterior_Lanza()
    {
        var cuenta = Abrir();

        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            cuenta.AplicarInteres(1m, new DateOnly(2026, 1, 1), "SISTEMA"));
    }

    [Fact]
    public void InteresPeriodo_CalculaProrrateo()
    {
        Assert.Equal(2.05m, CalculadoraInteres.InteresPeriodo(1000m, 2.5m, 30));
    }
}
