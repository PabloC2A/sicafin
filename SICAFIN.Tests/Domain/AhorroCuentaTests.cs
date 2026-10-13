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
    public void Abrir_SinTerminos_TomaLosPorDefecto()
    {
        Assert.Equal(SICAFIN.Domain.Productos.TerminosAhorro.PorDefecto, Abrir().Terminos);
    }

    [Fact]
    public void Abrir_CopiaLosTerminosDelProducto_YNoComparteLaInstancia()
    {
        // La foto de la cuenta es suya: ni cambia con el producto ni es el mismo objeto (EF no admite compartirlo).
        var delProducto = SICAFIN.Domain.Productos.TerminosAhorro.Crear(
            abono: SICAFIN.Domain.Productos.PeriodoAbono.Anual, diasDelAnio: 360, saldoMinimoApertura: 30m);

        var cuenta = CuentaAhorro.Abrir("AHO-01-000001", ClienteId, ProductoId, SucursalId, 2.5m,
            new DateOnly(2026, 1, 1), terminos: delProducto);

        Assert.Equal(delProducto, cuenta.Terminos);
        Assert.NotSame(delProducto, cuenta.Terminos);
    }

    [Fact]
    public void DepositarRetirar_MuevenSaldo()
    {
        var cuenta = Abrir();
        cuenta.Depositar(100m, cuenta.FechaApertura, "CAJERO1");
        cuenta.Retirar(30m, cuenta.FechaApertura, "CAJERO1");

        Assert.Equal(70m, cuenta.Saldo);
        Assert.Equal(2, cuenta.Movimientos.Count);
    }

    [Fact]
    public void Retirar_SinSaldo_Lanza()
    {
        var cuenta = Abrir();

        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            cuenta.Retirar(10m, cuenta.FechaApertura, "CAJERO1"));
    }

    [Fact]
    public void Cerrar_ConSaldo_Lanza()
    {
        var cuenta = Abrir();
        cuenta.Depositar(10m, new DateOnly(2026, 1, 2), "CAJERO1");

        var ex = Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            cuenta.Cerrar(new DateOnly(2026, 1, 2), "CAJERO1"));

        Assert.Contains("tiene saldo", ex.Message);
    }

    [Fact]
    public void Abonar_CorteAnterior_Lanza()
    {
        var cuenta = Abrir();

        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            cuenta.Abonar(new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 1), "SISTEMA"));
    }

    [Fact]
    public void InteresPeriodo_CalculaProrrateo()
    {
        Assert.Equal(2.05m, CalculadoraInteres.InteresPeriodo(1000m, 2.5m, 30));
    }

    [Fact]
    public void InteresPeriodo_PuntoMedio_VaAlCentavoPar()
    {
        // 36,50 × 1 % / 365 × 5 = 0,005 y 109,50 × 1 % / 365 × 5 = 0,015: HALF_EVEN.
        Assert.Equal(0.00m, CalculadoraInteres.InteresPeriodo(36.50m, 1m, 5));
        Assert.Equal(0.02m, CalculadoraInteres.InteresPeriodo(109.50m, 1m, 5));
    }

    [Fact]
    public void AplicarCargo_SinSaldo_Lanza()
    {
        var cuenta = Abrir();
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            cuenta.AplicarCargo(10m, cuenta.FechaApertura, "CAJERO1"));
    }

    [Fact]
    public void Movimiento_FechaValor_ExplicitaYRetroactiva()
    {
        var cuenta = Abrir();
        cuenta.Depositar(100m, new DateOnly(2026, 1, 5), "CAJERO1");
        cuenta.Retirar(10m, new DateOnly(2026, 1, 6), "CAJERO1");

        Assert.Equal(new DateOnly(2026, 1, 5), cuenta.Movimientos[0].FechaValor);
        Assert.Equal(new DateOnly(2026, 1, 6), cuenta.Movimientos[1].FechaValor);
    }

    [Fact]
    public void Ahorro_Cargo_Y_Retencion_Descuentan()
    {
        var cuenta = Abrir();
        cuenta.Depositar(100m, cuenta.FechaApertura, "CAJERO1");
        cuenta.AplicarCargo(2.50m, cuenta.FechaApertura, "CAJERO1", "Mantenimiento");
        cuenta.AplicarRetencion(0.50m, cuenta.FechaApertura, "CAJERO1");
        Assert.Equal(97m, cuenta.Saldo);
        Assert.Contains(cuenta.Movimientos, m => m.Tipo == TipoMovimientoAhorro.Cargo);
        Assert.Contains(cuenta.Movimientos, m => m.Tipo == TipoMovimientoAhorro.Retencion);
    }
}
