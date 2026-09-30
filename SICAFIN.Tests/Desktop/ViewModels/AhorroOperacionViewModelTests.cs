using MediatR;
using NSubstitute;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class AhorroOperacionViewModelTests
{
    private static CuentaAhorroDto Cuenta(string estado = "Activa", decimal saldo = 1000m) => new(
        Id: Guid.NewGuid(),
        NumeroCuenta: "AHO-01-000001",
        ClienteId: Guid.NewGuid(),
        ProductoAhorroId: Guid.NewGuid(),
        SucursalId: Guid.NewGuid(),
        TasaPactada: 3.5m,
        Saldo: saldo,
        Estado: estado,
        FechaApertura: new DateOnly(2026, 1, 10),
        FechaUltimoInteres: new DateOnly(2026, 9, 1),
        PlazoDias: null,
        FechaVencimiento: null,
        Movimientos: []);

    private static MedioPagoDto Efectivo() => new(
        Id: Guid.NewGuid(), Nombre: "Efectivo", Descripcion: null, EsEfectivo: true, Orden: 1, Activo: true);

    private static MedioPagoDto Transferencia() => new(
        Id: Guid.NewGuid(), Nombre: "Transferencia", Descripcion: null, EsEfectivo: false, Orden: 2, Activo: true);

    private static TurnoCajaDto Turno() => new(
        Id: Guid.NewGuid(), CajaId: Guid.NewGuid(), PersonalId: Guid.NewGuid(),
        AperturaEn: new DateTime(2026, 9, 28, 8, 0, 0), AbiertoPor: "cajero1",
        SaldoInicial: 500m, SaldoSistema: 500m, Estado: "Abierto",
        CierreEn: null, CerradoPor: null, SaldoConteo: null, Diferencia: null, Movimientos: []);

    private static AhorroOperacionViewModel CrearOperacion(
        IMediator mediador, NavigationStore navigationStore, CuentaAhorroDto cuenta, MedioPagoDto medio,
        TurnoCajaDto? turno)
    {
        var vm = new AhorroOperacionViewModel(mediador, new SesionActual(), navigationStore);
        vm.Cuenta = cuenta;
        vm.MediosPago.Add(medio);
        vm.MedioPagoId = medio.Id;
        vm.TurnoActivo = turno;
        return vm;
    }

    [Fact]
    public async Task Confirmar_SinCuenta_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = new AhorroOperacionViewModel(mediador, new SesionActual(), navigationStore);

        await vm.ConfirmarCommand.ExecuteAsync(null);

        Assert.Equal("Sin libreta cargada para operar.", navigationStore.NotificationMessage);
    }

    [Fact]
    public async Task Confirmar_CuentaInactiva_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearOperacion(mediador, navigationStore, Cuenta(estado: "Cerrada"), Efectivo(), Turno());
        vm.MontoOperacion = 100m;

        await vm.ConfirmarCommand.ExecuteAsync(null);

        Assert.Contains("No admite movimientos", navigationStore.NotificationMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Confirmar_MontoInvalido_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearOperacion(mediador, navigationStore, Cuenta(), Efectivo(), Turno());
        vm.MontoOperacion = 0m;

        await vm.ConfirmarCommand.ExecuteAsync(null);

        Assert.Equal(
            "El monto de la transacción debe ser mayor a $ 0.00.",
            Assert.Single(vm.GetErrors("MontoOperacion")));
        Assert.False(vm.ConfirmarCommand.CanExecute(null));
    }

    [Fact]
    public async Task Confirmar_EfectivoSinTurno_BloqueaPorReglaDeVentanilla()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearOperacion(mediador, navigationStore, Cuenta(), Efectivo(), turno: null);
        vm.MontoOperacion = 100m;

        await vm.ConfirmarCommand.ExecuteAsync(null);

        Assert.Equal(
            "Regla de Ventanilla: todo movimiento de efectivo exige turno de caja abierto.",
            navigationStore.NotificationMessage);
    }

    [Fact]
    public async Task Confirmar_NoEfectivoSinReferencia_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearOperacion(mediador, navigationStore, Cuenta(), Transferencia(), turno: null);
        vm.MontoOperacion = 100m;

        await vm.ConfirmarCommand.ExecuteAsync(null);

        Assert.Equal(
            "Para pagos sin efectivo escriba el número de referencia o comprobante.",
            Assert.Single(vm.GetErrors("Referencia")));
    }

    [Fact]
    public async Task Confirmar_RetiroConSaldoInsuficiente_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearOperacion(mediador, navigationStore, Cuenta(saldo: 50m), Efectivo(), Turno());
        vm.EsDeposito = false;
        vm.MontoOperacion = 100m;

        await vm.ConfirmarCommand.ExecuteAsync(null);

        Assert.Contains("Saldo insuficiente", navigationStore.NotificationMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Confirmar_DepositoValido_PideConfirmacionExplicita()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearOperacion(mediador, navigationStore, Cuenta(), Efectivo(), Turno());
        vm.MontoOperacion = 200m;

        await vm.ConfirmarCommand.ExecuteAsync(null);

        Assert.IsType<ConfirmationDialogViewModel>(navigationStore.CurrentModalViewModel);
    }

    [Fact]
    public async Task Inicializar_CargaCuentaMediosYTurno()
    {
        var cuenta = Cuenta();
        var efectivo = Efectivo();
        var turno = Turno();
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<ObtenerCuentaAhorro>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<CuentaAhorroDto>.Exitoso(cuenta));
        mediador.Send(Arg.Any<ListarMediosPago>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<MedioPagoDto>>.Exitoso([efectivo, Transferencia()]));
        mediador.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<TurnoCajaDto?>.Exitoso(turno));
        using var navigationStore = new NavigationStore();
        var vm = new AhorroOperacionViewModel(mediador, new SesionActual(), navigationStore);

        vm.Inicializar(new AhorroOperacionParams("AHO-01-000001", EsDeposito: true));
        for (int i = 0; i < 200 && vm.Cuenta is null; i++)
        {
            await Task.Delay(25);
        }

        Assert.Equal("Guardar dinero", vm.Titulo);
        Assert.NotNull(vm.Cuenta);
        Assert.Equal(efectivo.Id, vm.MedioPagoId);
        Assert.Equal("Turno de caja abierto", vm.TurnoTexto);
    }
}
