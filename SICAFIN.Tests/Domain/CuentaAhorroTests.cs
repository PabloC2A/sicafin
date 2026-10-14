using SICAFIN.Domain.Productos;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Ahorros;

namespace SICAFIN.Tests.Domain;

public sealed class CuentaAhorroTests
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

    private static CuentaAhorro AbrirAhorro(decimal tasa = 2.5m, int? plazo = null) =>
        CuentaAhorro.Abrir("AHO-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), tasa, new DateOnly(2026, 1, 1), plazo);

    [Fact]
    public void Ahorro_Abrir_Validaciones_Lanza()
    {
        Assert.Contains("El número de cuenta no tiene un formato válido", Assert.Throws<DomainException>(() => CuentaAhorro.Abrir("MALO", Guid.CreateVersion7(),
            Guid.CreateVersion7(), Guid.CreateVersion7(), 2.5m, new DateOnly(2026, 1, 1))).Message);
        Assert.Contains("El cliente es obligatorio", Assert.Throws<DomainException>(() => CuentaAhorro.Abrir("AHO-01-000001", Guid.Empty,
            Guid.CreateVersion7(), Guid.CreateVersion7(), 2.5m, new DateOnly(2026, 1, 1))).Message);
        Assert.Contains("El producto es obligatorio", Assert.Throws<DomainException>(() => CuentaAhorro.Abrir("AHO-01-000001", Guid.CreateVersion7(),
            Guid.Empty, Guid.CreateVersion7(), 2.5m, new DateOnly(2026, 1, 1))).Message);
        Assert.Contains("La sucursal es obligatoria", Assert.Throws<DomainException>(() => CuentaAhorro.Abrir("AHO-01-000001", Guid.CreateVersion7(),
            Guid.CreateVersion7(), Guid.Empty, 2.5m, new DateOnly(2026, 1, 1))).Message);
        Assert.Contains("La tasa pactada debe estar entre", Assert.Throws<DomainException>(() => AbrirAhorro(tasa: 101m)).Message);
        Assert.Contains("El plazo del depósito debe ser mayor a cero días", Assert.Throws<DomainException>(() => AbrirAhorro(plazo: 0)).Message);
    }

    [Fact]
    public void Ahorro_DPF_VencimientoYVencida()
    {
        var dpf = AbrirAhorro(plazo: 90);
        Assert.True(dpf.EsPlazoFijo);
        Assert.Equal(new DateOnly(2026, 1, 1).AddDays(90), dpf.FechaVencimiento);
        Assert.False(dpf.EstaVencida(new DateOnly(2026, 1, 15)));
        Assert.True(dpf.EstaVencida(new DateOnly(2026, 5, 1)));
        Assert.False(AbrirAhorro().EstaVencida(new DateOnly(2030, 1, 1)));
    }

    [Fact]
    public void Ahorro_RetirarDPF_Anticipado_Lanza_YVencido_Ok()
    {
        var dpf = AbrirAhorro(plazo: 90);
        dpf.Depositar(500m, dpf.FechaApertura, "CAJERO1");
        Assert.Contains("no admite retiros anticipados", Assert.Throws<DomainException>(() => dpf.Retirar(100m, new DateOnly(2026, 1, 15), "CAJERO1")).Message);
        dpf.Retirar(100m, new DateOnly(2026, 5, 1), "CAJERO1");
        Assert.Equal(400m, dpf.Saldo);
    }

    [Fact]
    public void Ahorro_Abonar_OkYCasosBorde()
    {
        // 1000 × 2,5 % / 365 × 30 días = 2,05: el interés sale del devengo, no de un monto dado.
        var c = AbrirAhorro();
        c.Depositar(1000m, c.FechaApertura, "CAJERO1");
        var corte = new DateOnly(2026, 1, 31);
        c.Devengar(corte);
        var abono = c.Abonar(corte, corte, "SISTEMA");
        Assert.Equal(2.05m, abono!.Monto);
        Assert.Equal(1002.05m, c.Saldo);

        // Sin interés causado no hay abono, pero el corte avanza para no abonar el periodo otra vez.
        var vacia = AbrirAhorro();
        vacia.Devengar(corte);
        Assert.Null(vacia.Abonar(corte, corte, "SISTEMA"));
        Assert.Equal(corte, vacia.FechaUltimoInteres);
    }

    [Fact]
    public void Ahorro_OperarEnCerrada_Lanza()
    {
        var c = AbrirAhorro();
        c.Cerrar(c.FechaApertura, "CAJERO1");
        Assert.Equal(EstadoCuentaAhorro.Cerrada, c.Estado);
        Assert.Contains("La cuenta está cerrada; no admite operaciones", Assert.Throws<DomainException>(() => c.Depositar(10m, c.FechaApertura, "CAJERO1")).Message);
        Assert.Contains("La cuenta está cerrada; no admite operaciones", Assert.Throws<DomainException>(() => c.Abonar(new DateOnly(2026, 2, 1), new DateOnly(2026, 2, 1), "SISTEMA")).Message);
        Assert.Contains("La cuenta está cerrada; no admite operaciones", Assert.Throws<DomainException>(() => c.AplicarCargo(1m, c.FechaApertura, "CAJERO1")).Message);
        Assert.Contains("La cuenta está cerrada; no admite operaciones", Assert.Throws<DomainException>(() => c.Cerrar(c.FechaApertura, "CAJERO1")).Message);
    }

    [Fact]
    public void Ahorro_Cargo_YRetencion_TresDecimales_Lanza()
    {
        var c = AbrirAhorro();
        c.Depositar(100m, c.FechaApertura, "CAJERO1");
        Assert.Contains("El cargo admite máximo", Assert.Throws<DomainException>(() => c.AplicarCargo(1.111m, c.FechaApertura, "CAJERO1")).Message);
        Assert.Contains("La retención admite máximo", Assert.Throws<DomainException>(() => c.AplicarRetencion(1.111m, c.FechaApertura, "CAJERO1")).Message);
        Assert.Contains("Saldo insuficiente para la retención", Assert.Throws<DomainException>(() => c.AplicarRetencion(500m, c.FechaApertura, "CAJERO1")).Message);
    }

    [Fact]
    public void Ahorro_Cerrar_SinUsuario_Lanza()
    {
        var c = AbrirAhorro();
        Assert.Contains("El usuario que cierra es obligatorio", Assert.Throws<DomainException>(() => c.Cerrar(c.FechaApertura, "  ")).Message);
    }
}
