using NSubstitute;
using SICAFIN.Application.Ahorros;
using SICAFIN.Application.Contabilidad;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Asiento de un renglón del libro de ahorro. Cada lado sale por el rol del producto (en la referencia de fondos, por el
/// canal de pago) y, si falta, por la operación global. La parte de sobregiro va a su control. La cuenta de ingreso de un
/// cargo y la del tramo de una retención prevalecen sobre el rol. Un renglón sin cuenta se rechaza y no deja asiento.
/// </summary>
public sealed class ContabilizadorDeAhorroTests
{
    private static readonly Guid Producto = Guid.CreateVersion7();
    private static readonly Guid Sucursal = Guid.CreateVersion7();
    private static readonly Guid Ventanilla = Guid.CreateVersion7();
    private static readonly DateOnly Fecha = new(2026, 10, 11);

    [Fact]
    public async Task DepositoPorCanal_DebitaLaCuentaDelCanalYAcreditaElControl()
    {
        var asientos = ContabilidadPruebas.Asientos();

        var r = await Asentar(asientos, RolesDeposito(), RenglonDe(TipoMovimientoAhorro.Deposito, 100m));

        Assert.True(r.EsExitoso, MensajesDe(r));
        await asientos.Received(1).AgregarAsync(
            Arg.Is<AsientoContable>(a =>
                a.EstaBalanceado &&
                a.Partidas.Any(p => p.CuentaCodigo == "1.1.01.05.05" && p.Debe == 100m) &&
                a.Partidas.Any(p => p.CuentaCodigo == "2.1.01.35.05" && p.Haber == 100m)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RetiroConSobregiro_LaParteDeSobregiroVaAlControlDeSobregiro()
    {
        var asientos = ContabilidadPruebas.Asientos();
        var roles = ContabilidadPruebas.MapeosRol(
            MapeoRolProducto.Crear(Producto, RolContableAhorro.ReferenciaFondos, "1.1.01.05.05", Ventanilla),
            MapeoRolProducto.Crear(Producto, RolContableAhorro.Control, "2.1.01.35.05"),
            MapeoRolProducto.Crear(Producto, RolContableAhorro.ControlSobregiro, "1.1.02.20.01"));

        // Saldo 50 y retiro de 80: 50 salen del saldo y 30 quedan en sobregiro.
        var renglon = ContabilizadorDeAhorro.Previsto(TipoMovimientoAhorro.Retiro, 50m, 80m, Fecha);

        var r = await Asentar(asientos, roles, renglon);

        Assert.True(r.EsExitoso, MensajesDe(r));
        await asientos.Received(1).AgregarAsync(
            Arg.Is<AsientoContable>(a =>
                a.EstaBalanceado &&
                a.Partidas.Any(p => p.CuentaCodigo == "2.1.01.35.05" && p.Debe == 50m) &&
                a.Partidas.Any(p => p.CuentaCodigo == "1.1.02.20.01" && p.Debe == 30m) &&
                a.Partidas.Where(p => p.CuentaCodigo == "1.1.01.05.05").Sum(p => p.Haber) == 80m),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SobregiroSinCuentaDeControl_RechazaSinAsiento()
    {
        var asientos = ContabilidadPruebas.Asientos();
        var roles = ContabilidadPruebas.MapeosRol(
            MapeoRolProducto.Crear(Producto, RolContableAhorro.ReferenciaFondos, "1.1.01.05.05", Ventanilla),
            MapeoRolProducto.Crear(Producto, RolContableAhorro.Control, "2.1.01.35.05"));

        var r = await Asentar(asientos, roles, ContabilizadorDeAhorro.Previsto(TipoMovimientoAhorro.Retiro, 50m, 80m, Fecha));

        Assert.False(r.EsExitoso);
        Assert.Contains("sobregiros concedidos", MensajesDe(r));
        await asientos.DidNotReceive().AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CargoConCuentaDeIngreso_PrevaleceSobreElRolDeIngresos()
    {
        var asientos = ContabilidadPruebas.Asientos();
        var roles = RolesConIngresos("5.4.90.10.10");

        var r = await Asentar(asientos, roles, RenglonDe(TipoMovimientoAhorro.Cargo, 25m), cuentaCredito: "5.4.90.05.15");

        Assert.True(r.EsExitoso, MensajesDe(r));
        await asientos.Received(1).AgregarAsync(
            Arg.Is<AsientoContable>(a =>
                a.EstaBalanceado &&
                a.Partidas.Any(p => p.CuentaCodigo == "5.4.90.05.15" && p.Haber == 25m) &&
                !a.Partidas.Any(p => p.CuentaCodigo == "5.4.90.10.10")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CargoSinCuentaDeIngreso_UsaElRolDeIngresos()
    {
        var asientos = ContabilidadPruebas.Asientos();

        var r = await Asentar(asientos, RolesConIngresos("5.4.90.10.10"), RenglonDe(TipoMovimientoAhorro.Cargo, 25m));

        Assert.True(r.EsExitoso, MensajesDe(r));
        await asientos.Received(1).AgregarAsync(
            Arg.Is<AsientoContable>(a => a.Partidas.Any(p => p.CuentaCodigo == "5.4.90.10.10" && p.Haber == 25m)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CargoSinRolDeIngresos_RechazaNombrandoElRolQueFalta()
    {
        var asientos = ContabilidadPruebas.Asientos();

        var r = await Asentar(asientos, RolesDeposito(), RenglonDe(TipoMovimientoAhorro.Cargo, 25m));

        Assert.False(r.EsExitoso);
        Assert.Contains("ingresos por cargos", MensajesDe(r));
        await asientos.DidNotReceive().AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RetencionSinCuentaDelTramo_RechazaSinAsiento()
    {
        var asientos = ContabilidadPruebas.Asientos();

        var r = await Asentar(asientos, ContabilidadPruebas.RolesDeAhorroCompletos(), RenglonDe(TipoMovimientoAhorro.Retencion, 10m));

        Assert.False(r.EsExitoso);
        Assert.Contains("cuenta de impuesto", MensajesDe(r));
        await asientos.DidNotReceive().AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RetencionPorTramo_AcreditaLaCuentaDelTramoYNoLaGlobal()
    {
        var asientos = ContabilidadPruebas.Asientos();
        var roles = ContabilidadPruebas.MapeosRol(
            MapeoRolProducto.Crear(Producto, RolContableAhorro.Control, "2.1.01.35.05"));

        var r = await Asentar(asientos, roles, RenglonDe(TipoMovimientoAhorro.Retencion, 10m), cuentaCredito: "2.5.05.10");

        Assert.True(r.EsExitoso, MensajesDe(r));
        await asientos.Received(1).AgregarAsync(
            Arg.Is<AsientoContable>(a =>
                a.EstaBalanceado &&
                a.Partidas.Any(p => p.CuentaCodigo == "2.1.01.35.05" && p.Debe == 10m) &&
                a.Partidas.Any(p => p.CuentaCodigo == "2.5.05.10" && p.Haber == 10m) &&
                !a.Partidas.Any(p => p.CuentaCodigo == "2.5.90.90.05")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Interes_SeAsientaPorRolDeInteresesYComparteLaOperacionDelRenglon()
    {
        var asientos = ContabilidadPruebas.Asientos();
        var roles = ContabilidadPruebas.MapeosRol(
            MapeoRolProducto.Crear(Producto, RolContableAhorro.InteresCausadoPorPagar, "2.5.01.90.10"),
            MapeoRolProducto.Crear(Producto, RolContableAhorro.Control, "2.1.01.35.05"));
        var operacion = Guid.CreateVersion7();
        var renglon = new ContabilizadorDeAhorro.Renglon(TipoMovimientoAhorro.Interes, 25m, 0m, Fecha, operacion);

        var r = await Asentar(asientos, roles, renglon);

        Assert.True(r.EsExitoso, MensajesDe(r));
        await asientos.Received(1).AgregarAsync(
            Arg.Is<AsientoContable>(a =>
                a.EstaBalanceado &&
                a.GrupoTransaccionId == operacion &&
                a.Partidas.Any(p => p.CuentaCodigo == "2.5.01.90.10" && p.Debe == 25m) &&
                a.Partidas.Any(p => p.CuentaCodigo == "2.1.01.35.05" && p.Haber == 25m)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CierreContable_BloqueaElRenglonSinAsiento()
    {
        var asientos = ContabilidadPruebas.Asientos();

        var r = await Asentar(asientos, RolesDeposito(), RenglonDe(TipoMovimientoAhorro.Deposito, 100m),
            cierres: CierreHasta(Fecha));

        Assert.False(r.EsExitoso);
        Assert.Contains("cierre contable", MensajesDe(r));
        await asientos.DidNotReceive().AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SoloValidar_NoAsientaNiNumera()
    {
        var asientos = ContabilidadPruebas.Asientos();

        var r = await Asentar(asientos, RolesDeposito(), RenglonDe(TipoMovimientoAhorro.Deposito, 100m), soloValidar: true);

        Assert.True(r.EsExitoso, MensajesDe(r));
        Assert.Null(r.Valor);
        await asientos.DidNotReceive().AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
        await asientos.DidNotReceive().SiguienteNumeroAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AbonoQueRepagaElSobregiro_LaParteRepagadaVaAlControlDeSobregiro()
    {
        var asientos = ContabilidadPruebas.Asientos();
        var roles = ContabilidadPruebas.MapeosRol(
            MapeoRolProducto.Crear(Producto, RolContableAhorro.ReferenciaFondos, "1.1.01.05.05", Ventanilla),
            MapeoRolProducto.Crear(Producto, RolContableAhorro.Control, "2.1.01.35.05"),
            MapeoRolProducto.Crear(Producto, RolContableAhorro.ControlSobregiro, "1.1.02.20.01"));

        // Saldo -40 y abono de 100: 40 repagan el sobregiro y 60 entran al saldo.
        var renglon = ContabilizadorDeAhorro.Previsto(TipoMovimientoAhorro.Deposito, -40m, 100m, Fecha);

        var r = await Asentar(asientos, roles, renglon);

        Assert.True(r.EsExitoso, MensajesDe(r));
        await asientos.Received(1).AgregarAsync(
            Arg.Is<AsientoContable>(a =>
                a.EstaBalanceado &&
                a.Partidas.Where(p => p.CuentaCodigo == "1.1.01.05.05").Sum(p => p.Debe) == 100m &&
                a.Partidas.Any(p => p.CuentaCodigo == "2.1.01.35.05" && p.Haber == 60m) &&
                a.Partidas.Any(p => p.CuentaCodigo == "1.1.02.20.01" && p.Haber == 40m)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RolQueElProductoNoTiene_RechazaSinAsientoNiRespaldo()
    {
        // Sin rol de control en el producto no hay cuenta de la que salir: no hay respaldo, la operación se rechaza.
        var asientos = ContabilidadPruebas.Asientos();
        var roles = ContabilidadPruebas.MapeosRol(
            MapeoRolProducto.Crear(Producto, RolContableAhorro.ReferenciaFondos, "1.1.01.05.05", Ventanilla));

        var r = await Asentar(asientos, roles, RenglonDe(TipoMovimientoAhorro.Deposito, 100m));

        Assert.False(r.EsExitoso);
        Assert.Contains("depósitos de socios", MensajesDe(r));
        await asientos.DidNotReceive().AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }

    // ---- Helpers -------------------------------------------------------------

    private static ContabilizadorDeAhorro.Renglon RenglonDe(TipoMovimientoAhorro tipo, decimal monto) =>
        new(tipo, monto, 0m, Fecha, Guid.CreateVersion7());

    private static IMapeoRolProductoRepositorio RolesDeposito() =>
        ContabilidadPruebas.MapeosRol(
            MapeoRolProducto.Crear(Producto, RolContableAhorro.ReferenciaFondos, "1.1.01.05.05", Ventanilla),
            MapeoRolProducto.Crear(Producto, RolContableAhorro.ReferenciaFondos, "1.1.01.05.10"),
            MapeoRolProducto.Crear(Producto, RolContableAhorro.Control, "2.1.01.35.05"));

    private static IMapeoRolProductoRepositorio RolesConIngresos(string cuentaIngresos) =>
        ContabilidadPruebas.MapeosRol(
            MapeoRolProducto.Crear(Producto, RolContableAhorro.ReferenciaFondos, "1.1.01.05.05", Ventanilla),
            MapeoRolProducto.Crear(Producto, RolContableAhorro.Control, "2.1.01.35.05"),
            MapeoRolProducto.Crear(Producto, RolContableAhorro.IngresosPorCargos, cuentaIngresos));

    private static ICierreContableRepositorio CierreHasta(DateOnly fechaCierre)
    {
        var cierres = Substitute.For<ICierreContableRepositorio>();
        cierres.UltimoCierreAsync(Sucursal, Arg.Any<CancellationToken>())
            .Returns(CierreContable.Crear(Sucursal, fechaCierre, "T"));
        return cierres;
    }

    private static Task<Resultado<int?>> Asentar(
        IAsientoRepositorio asientos,
        IMapeoRolProductoRepositorio roles,
        ContabilizadorDeAhorro.Renglon renglon,
        string? cuentaCredito = null,
        ICierreContableRepositorio? cierres = null,
        bool soloValidar = false)
    {
        var cuenta = CuentaAhorro.Abrir("AHO-01-000001", Guid.CreateVersion7(), Producto, Sucursal, 2m, new DateOnly(2026, 9, 1));
        var contexto = new ContabilizadorDeAhorro.Contexto(
            asientos, ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(), roles, cierres);
        return ContabilizadorDeAhorro.AsentarAsync(contexto, cuenta, renglon, Ventanilla, "T", "Movimiento de ahorros",
            cuentaCredito, soloValidar, CancellationToken.None);
    }

    private static string MensajesDe(Resultado<int?> r) =>
        string.Join("; ", r.Errores.Select(e => e.Mensaje));
}
