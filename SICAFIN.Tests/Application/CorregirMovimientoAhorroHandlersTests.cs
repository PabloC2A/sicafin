using NSubstitute;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Handlers;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Pruebas adversariales de corrección de movimientos en ventanilla: propiedad de turno, rechazo sobre turno cerrado,
/// reverso de depósito y ajuste atómico de retiro con asiento inverso + nuevo asiento.
/// </summary>
public sealed class CorregirMovimientoAhorroHandlersTests
{
    private static readonly DateOnly Hoy = new(2026, 3, 15);
    private const string Cajero = "CAJERO1";

    private static (CuentaAhorro Cuenta, TurnoCaja Turno, MedioPago Efectivo) EscenarioConDeposito(decimal deposito = 200m)
    {
        var efectivo = MedioPago.Crear("Efectivo", esEfectivo: true, orden: 1);
        var turno = TurnoCaja.Abrir(Guid.CreateVersion7(), Guid.CreateVersion7(), 500m, Cajero);
        var cuenta = CuentaAhorro.Abrir("AHO-01-000201", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), 3m, Hoy, usuarioId: Cajero);
        cuenta.Depositar(deposito, Hoy, Cajero, turno.Id, efectivo.Id);
        turno.RegistrarMovimiento(TipoMovimientoCaja.Entrada, deposito, Cajero, $"Depósito {cuenta.NumeroCuenta}", fechaValor: Hoy);
        return (cuenta, turno, efectivo);
    }

    private static (
        ICuentaAhorroRepositorio Cuentas,
        ITurnoCajaRepositorio Turnos,
        IAsientoRepositorio Asientos,
        List<AsientoContable> AsientosGuardados,
        IUnitOfWork Uow,
        IFechaOperativa Fecha,
        ICargoRepositorio CatalogoCargos,
        ICargoCuentaAhorroRepositorio CargosCuenta,
        ICierreContableRepositorio Cierres) Repositorios(CuentaAhorro cuenta, TurnoCaja turno)
    {
        var cuentas = Substitute.For<ICuentaAhorroRepositorio>();
        cuentas.ObtenerPorIdAsync(cuenta.Id, Arg.Any<CancellationToken>()).Returns(cuenta);
        var turnos = Substitute.For<ITurnoCajaRepositorio>();
        turnos.ObtenerPorIdAsync(turno.Id, Arg.Any<CancellationToken>()).Returns(turno);

        var agregados = new List<AsientoContable>();
        var asientos = ContabilidadPruebas.Asientos();
        asientos.AgregarAsync(Arg.Do<AsientoContable>(agregados.Add), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(Hoy);
        var catalogoCargos = Substitute.For<ICargoRepositorio>();
        var cargosCuenta = Substitute.For<ICargoCuentaAhorroRepositorio>();
        cargosCuenta.ListarActivosAsync(cuenta.Id, Arg.Any<MomentoCargo?>(), Arg.Any<CancellationToken>())
            .Returns([]);
        var cierres = Substitute.For<ICierreContableRepositorio>();

        return (cuentas, turnos, asientos, agregados, uow, fecha, catalogoCargos, cargosCuenta, cierres);
    }

    [Fact]
    public async Task Deshacer_TurnoDeOtroCajeroOTurnoCerrado_RechazaSinGuardar()
    {
        var (cuenta, turno, _) = EscenarioConDeposito();
        var movId = cuenta.Movimientos[0].Id;
        var r = Repositorios(cuenta, turno);

        var handler = new DeshacerMovimientoAhorroHandler(
            r.Cuentas, r.Turnos, r.Asientos, ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(),
            ContabilidadPruebas.RolesDeAhorroCompletos(), r.CatalogoCargos, r.CargosCuenta, r.Cierres, r.Uow, r.Fecha);

        var otroCajero = await handler.Handle(
            new DeshacerMovimientoAhorro(cuenta.Id, movId, "Error de digitación", "CAJERO2"),
            CancellationToken.None);
        Assert.False(otroCajero.EsExitoso);
        Assert.Equal("FORBIDDEN", otroCajero.Errores[0].Codigo);

        turno.Cerrar(turno.SaldoSistema, Cajero);
        var turnoCerrado = await handler.Handle(
            new DeshacerMovimientoAhorro(cuenta.Id, movId, "Error de digitación", Cajero),
            CancellationToken.None);
        Assert.False(turnoCerrado.EsExitoso);
        Assert.Equal("BUSINESS_RULE", turnoCerrado.Errores[0].Codigo);

        await r.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Deshacer_DepositoEnEfectivo_ReversaSaldoCajaYAsientoBalanceado()
    {
        var (cuenta, turno, _) = EscenarioConDeposito(200m);
        var movId = cuenta.Movimientos[0].Id;
        Assert.Equal(700m, turno.SaldoSistema);
        var r = Repositorios(cuenta, turno);

        var handler = new DeshacerMovimientoAhorroHandler(
            r.Cuentas, r.Turnos, r.Asientos, ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(),
            ContabilidadPruebas.RolesDeAhorroCompletos(), r.CatalogoCargos, r.CargosCuenta, r.Cierres, r.Uow, r.Fecha);

        var res = await handler.Handle(
            new DeshacerMovimientoAhorro(cuenta.Id, movId, "Monto digitado por error", Cajero),
            CancellationToken.None);

        Assert.True(res.EsExitoso, string.Join(" | ", res.Errores.Select(e => e.Mensaje)));
        Assert.Equal(0m, cuenta.Saldo);
        Assert.Equal(500m, turno.SaldoSistema);
        var asiento = Assert.Single(r.AsientosGuardados);
        Assert.True(asiento.EstaBalanceado);
        Assert.Equal(200m, asiento.TotalDebe);
        Assert.Equal("AHORRO_REVERSO_DEPOSITO", asiento.Origen);
        await r.Uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Ajustar_RetiroEnEfectivo_DeshaceOriginalYAplicaNuevoMontoEnUnaSolaOperacion()
    {
        var efectivo = MedioPago.Crear("Efectivo", esEfectivo: true, orden: 1);
        var turno = TurnoCaja.Abrir(Guid.CreateVersion7(), Guid.CreateVersion7(), 500m, Cajero);
        var cuenta = CuentaAhorro.Abrir("AHO-01-000202", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), 3m, Hoy, usuarioId: Cajero);
        cuenta.Depositar(500m, Hoy, Cajero, turno.Id, efectivo.Id);
        var retiro = cuenta.Retirar(100m, Hoy, Cajero, turno.Id, efectivo.Id);
        turno.RegistrarMovimiento(TipoMovimientoCaja.Salida, 100m, Cajero, "Retiro", fechaValor: Hoy);
        Assert.Equal(400m, cuenta.Saldo);
        Assert.Equal(400m, turno.SaldoSistema);

        var r = Repositorios(cuenta, turno);
        var medios = Substitute.For<IMedioPagoRepositorio>();
        medios.ObtenerPorIdAsync(efectivo.Id, Arg.Any<CancellationToken>()).Returns(efectivo);

        var handler = new AjustarMovimientoAhorroHandler(
            r.Cuentas, medios, r.Turnos, r.Asientos, ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(),
            ContabilidadPruebas.RolesDeAhorroCompletos(), r.CatalogoCargos, r.CargosCuenta, r.Cierres, r.Uow, r.Fecha);

        var res = await handler.Handle(
            new AjustarMovimientoAhorro(cuenta.Id, retiro.Id, 150m, "Corrección de comprobante", Cajero),
            CancellationToken.None);

        Assert.True(res.EsExitoso, string.Join(" | ", res.Errores.Select(e => e.Mensaje)));
        Assert.Equal(350m, cuenta.Saldo);
        Assert.Equal(350m, turno.SaldoSistema);
        Assert.Equal(2, r.AsientosGuardados.Count);
        Assert.Contains(r.AsientosGuardados, a => a.Origen == "AHORRO_REVERSO_RETIRO" && a.EstaBalanceado && a.TotalDebe == 100m);
        Assert.Contains(r.AsientosGuardados, a => a.Origen == "AHORRO_RETIRO" && a.EstaBalanceado && a.TotalDebe == 150m);
        await r.Uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Deshacer_RetiroEnEfectivo_RestauraSaldoCuentaYTernoConAsientoBalanceado()
    {
        var efectivo = MedioPago.Crear("Efectivo", esEfectivo: true, orden: 1);
        var turno = TurnoCaja.Abrir(Guid.CreateVersion7(), Guid.CreateVersion7(), 500m, Cajero);
        var cuenta = CuentaAhorro.Abrir("AHO-01-000203", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), 3m, Hoy, usuarioId: Cajero);
        cuenta.Depositar(300m, Hoy, Cajero, turno.Id, efectivo.Id);
        var retiro = cuenta.Retirar(120m, Hoy, Cajero, turno.Id, efectivo.Id);
        turno.RegistrarMovimiento(TipoMovimientoCaja.Salida, 120m, Cajero, "Retiro", fechaValor: Hoy);
        var r = Repositorios(cuenta, turno);

        var handler = new DeshacerMovimientoAhorroHandler(
            r.Cuentas, r.Turnos, r.Asientos, ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(),
            ContabilidadPruebas.RolesDeAhorroCompletos(), r.CatalogoCargos, r.CargosCuenta, r.Cierres, r.Uow, r.Fecha);

        var res = await handler.Handle(new DeshacerMovimientoAhorro(cuenta.Id, retiro.Id, "Digitación errada", Cajero), CancellationToken.None);

        Assert.True(res.EsExitoso, string.Join(" | ", res.Errores.Select(e => e.Mensaje)));
        Assert.Equal(300m, cuenta.Saldo);
        Assert.Equal(500m, turno.SaldoSistema);
        Assert.Contains(r.AsientosGuardados, a => a.Origen == "AHORRO_REVERSO_RETIRO" && a.EstaBalanceado && a.TotalDebe == 120m);
        await r.Uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Ajustar_DepositoExitoso_YFalloEnSegundoPaso_DescartaCambios()
    {
        var (cuenta, turno, efectivo) = EscenarioConDeposito(200m);
        var depId = cuenta.Movimientos[0].Id;
        var r = Repositorios(cuenta, turno);
        var medios = Substitute.For<IMedioPagoRepositorio>();
        medios.ObtenerPorIdAsync(efectivo.Id, Arg.Any<CancellationToken>()).Returns(efectivo);
        var handler = new AjustarMovimientoAhorroHandler(
            r.Cuentas, medios, r.Turnos, r.Asientos, ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(),
            ContabilidadPruebas.RolesDeAhorroCompletos(), r.CatalogoCargos, r.CargosCuenta, r.Cierres, r.Uow, r.Fecha);

        var ok = await handler.Handle(new AjustarMovimientoAhorro(cuenta.Id, depId, 350m, "Corrección de papeleta", Cajero), CancellationToken.None);
        Assert.True(ok.EsExitoso, string.Join(" | ", ok.Errores.Select(e => e.Mensaje)));
        Assert.Equal(350m, cuenta.Saldo);
        Assert.Equal(850m, turno.SaldoSistema);
        Assert.Contains(r.AsientosGuardados, a => a.Origen == "AHORRO_REVERSO_DEPOSITO" && a.EstaBalanceado && a.TotalDebe == 200m);
        Assert.Contains(r.AsientosGuardados, a => a.Origen == "AHORRO_DEPOSITO" && a.EstaBalanceado && a.TotalDebe == 350m);

        // Si el segundo paso excede el saldo disponible, se descartan los cambios del reverso previo.
        var retiro = cuenta.Retirar(100m, Hoy, Cajero, turno.Id, efectivo.Id);
        var fallo = await handler.Handle(new AjustarMovimientoAhorro(cuenta.Id, retiro.Id, 900m, "Excede saldo", Cajero), CancellationToken.None);
        Assert.False(fallo.EsExitoso);
        r.Uow.Received(1).DescartarCambios();
    }
}
