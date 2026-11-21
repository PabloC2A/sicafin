using MediatR;
using NSubstitute;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class AhorroMantenimientoViewModelTests
{
    [Fact]
    public void VolverALibreta_ConservaNumeroDeCuenta()
    {
        using var nav = new NavigationStore();
        var vm = CrearMantenimiento(Substitute.For<IMediator>(), nav);
        vm.Cuenta = Cuenta();
        string? ruta = null;
        object? parametro = null;
        nav.NavegacionSolicitada += (r, p) => { ruta = r; parametro = p; };
        vm.VolverALibretaCommand.Execute(null);
        Assert.Equal(SICAFIN.Desktop.Navigation.Routes.Rutas.Ahorros, ruta);
        Assert.Equal(vm.Cuenta.NumeroCuenta, parametro);
    }

    [Fact]
    public void BuscarOtroSocio_AbreSelectorSinModificarLaCuenta()
    {
        using var nav = new NavigationStore();
        var dialogos = Substitute.For<IDialogService>();
        var vm = new AhorroMantenimientoViewModel(Substitute.For<IMediator>(), AhorroFase5Datos.Sesion(), nav, dialogos)
        { Cuenta = Cuenta() };
        var anterior = vm.Cuenta;
        vm.BuscarOtroSocioCommand.Execute(null);
        dialogos.Received(1).MostrarSelectorSocio(Arg.Any<Action<SICAFIN.Application.Clientes.Dtos.SocioOperativoDto>>(), null);
        Assert.Same(anterior, vm.Cuenta);
    }

    [Fact]
    public void InteresMensual_NoDependeDeDias_SiempreConfirma()
    {
        // El interés ya no corre por días: cada cuenta devenga y abona según su propio periodo. El campo de días no bloquea.
        var mediador = Substitute.For<IMediator>();
        using var navegacion = new NavigationStore();
        var vm = CrearMantenimiento(mediador, navegacion);
        vm.DiasInteres = 0;

        Assert.True(vm.InteresMensualCommand.CanExecute(null));
        Assert.False(vm.CapitalizarCommand.CanExecute(null)); // Requiere cuenta, no un número de días.
        vm.InteresMensualCommand.Execute(null);
        Assert.IsType<ConfirmationDialogViewModel>(navegacion.CurrentModalViewModel);
    }

    private static CuentaAhorroDto Cuenta(decimal saldo = 1000m) => new(
        Id: Guid.NewGuid(), NumeroCuenta: "AHO-01-000001", ClienteId: Guid.NewGuid(),
        ProductoAhorroId: Guid.NewGuid(), SucursalId: Guid.NewGuid(), TasaPactada: 3.5m,
        Saldo: saldo, Estado: "Activa", FechaApertura: new DateOnly(2026, 1, 10),
        FechaUltimoInteres: new DateOnly(2026, 9, 1), PlazoDias: null,
        FechaVencimiento: null, Movimientos: []);

    private static AhorroMantenimientoViewModel CrearMantenimiento(
        IMediator mediador, NavigationStore navigationStore)
        => new(mediador, AhorroFase5Datos.Sesion(), navigationStore);

    [Fact]
    public async Task Buscar_NumeroVacio_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearMantenimiento(mediador, navigationStore);
        vm.BusquedaNumeroCuenta = "   ";

        await vm.BuscarCommand.ExecuteAsync(null);

        Assert.Equal(
            "Ingrese un número de cuenta para consultar.",
            Assert.Single(vm.GetErrors("BusquedaNumeroCuenta")));
    }

    [Fact]
    public async Task Capitalizar_SinCuenta_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearMantenimiento(mediador, navigationStore);
        vm.DiasInteres = 30;

        await vm.CapitalizarCommand.ExecuteAsync(null);

        Assert.Equal("Consulte una libreta primero.", navigationStore.MensajeNotificacion);
    }

    [Fact]
    public async Task Capitalizar_SinDias_ConfirmaElInteresCausadoHastaHoy()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearMantenimiento(mediador, navigationStore);
        vm.Cuenta = Cuenta();
        vm.DiasInteres = 0;

        await vm.CapitalizarCommand.ExecuteAsync(null);

        Assert.IsType<ConfirmationDialogViewModel>(navigationStore.CurrentModalViewModel);
    }

    [Fact]
    public async Task Capitalizar_Exito_ConfirmaInteresNeto()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<CapitalizarInteresConRetencion>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<decimal>.Exitoso(12.50m));
        mediador.Send(Arg.Any<ObtenerCuentaAhorro>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<CuentaAhorroDto>.Exitoso(Cuenta()));
        using var navigationStore = new NavigationStore();
        var vm = CrearMantenimiento(mediador, navigationStore);
        vm.Cuenta = Cuenta();
        vm.DiasInteres = 30;

        await vm.CapitalizarCommand.ExecuteAsync(null);

        var confirmacion = Assert.IsType<ConfirmationDialogViewModel>(navigationStore.CurrentModalViewModel);
        await mediador.DidNotReceive().Send(Arg.Any<CapitalizarInteresConRetencion>(), Arg.Any<CancellationToken>());
        confirmacion.ConfirmCommand.Execute(null);
        for (var i = 0; i < 100 && string.IsNullOrWhiteSpace(navigationStore.MensajeNotificacion); i++)
            await Task.Delay(10);

        Assert.Contains("Interés neto capitalizado", navigationStore.MensajeNotificacion, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AplicarCargo_MontoInvalido_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearMantenimiento(mediador, navigationStore);
        vm.Cuenta = Cuenta();
        vm.MontoCargo = 0m;

        await vm.AplicarCargoCommand.ExecuteAsync(null);

        Assert.Equal(
            "El monto del cargo debe ser mayor a $ 0.00.",
            Assert.Single(vm.GetErrors("MontoCargo")));
        Assert.False(vm.AplicarCargoCommand.CanExecute(null));
    }

    [Fact]
    public async Task AplicarCargo_Valido_LimpiaMontoYConfirma()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<AplicarCargoAhorro>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        mediador.Send(Arg.Any<ObtenerCuentaAhorro>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<CuentaAhorroDto>.Exitoso(Cuenta()));
        using var navigationStore = new NavigationStore();
        var vm = CrearMantenimiento(mediador, navigationStore);
        vm.Cuenta = Cuenta();
        vm.MontoCargo = 5m;

        await vm.AplicarCargoCommand.ExecuteAsync(null);

        var confirmacion = Assert.IsType<ConfirmationDialogViewModel>(navigationStore.CurrentModalViewModel);
        await mediador.DidNotReceive().Send(Arg.Any<AplicarCargoAhorro>(), Arg.Any<CancellationToken>());
        confirmacion.ConfirmCommand.Execute(null);
        for (var i = 0; i < 100 && string.IsNullOrWhiteSpace(navigationStore.MensajeNotificacion); i++)
            await Task.Delay(10);

        Assert.Contains("aplicado", navigationStore.MensajeNotificacion, StringComparison.Ordinal);
        Assert.Null(vm.MontoCargo);
    }

    [Fact]
    public async Task Cerrar_ConSaldo_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearMantenimiento(mediador, navigationStore);
        vm.Cuenta = Cuenta(saldo: 100m);

        vm.CerrarCommand.Execute(null);

        Assert.Contains("el saldo debe ser $ 0.00", navigationStore.MensajeNotificacion, StringComparison.Ordinal);
        Assert.Null(navigationStore.CurrentModalViewModel);
    }

    [Fact]
    public void Cerrar_SaldoCero_PideConfirmacionPeligrosa()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearMantenimiento(mediador, navigationStore);
        vm.Cuenta = Cuenta(saldo: 0m);

        vm.CerrarCommand.Execute(null);

        Assert.IsType<ConfirmationDialogViewModel>(navigationStore.CurrentModalViewModel);
    }
}
