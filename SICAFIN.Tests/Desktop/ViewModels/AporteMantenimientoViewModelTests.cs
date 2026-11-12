using MediatR;
using NSubstitute;
using SICAFIN.Application.Aportes.Comandos;
using SICAFIN.Application.Aportes.Consultas;
using SICAFIN.Application.Aportes.Dtos;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Captaciones.Aportes;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class AporteMantenimientoViewModelTests
{
    private static MedioPagoDto Efectivo() => new(
        Id: Guid.NewGuid(), Nombre: "Efectivo", Descripcion: null, EsEfectivo: true, Orden: 1, Activo: true);

    private static FilaExcedenteDto Fila() => new(
        CuentaId: Guid.NewGuid(), NumeroCuenta: "APO-01-000001", ClienteId: Guid.NewGuid(),
        Certificados: 50, ExcedentePorPagar: 25.50m);

    private static AporteMantenimientoViewModel CrearMantenimiento(IMediator mediador, NavigationStore navigationStore)
        => new(mediador, AporteFase6Datos.Sesion(), navigationStore, FechaFija.Defecto);

    [Fact]
    public void Ctor_EjercicioPorDefecto_EsAnioAnterior()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearMantenimiento(mediador, navigationStore);

        Assert.Equal(FechaFija.Defecto.Hoy.Year - 1, vm.Ejercicio);
    }

    [Fact]
    public async Task Liquidar_SinCuenta_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearMantenimiento(mediador, navigationStore);

        await vm.LiquidarCommand.ExecuteAsync(null);

        Assert.Equal("Elija una cuenta de aportes activa.", navigationStore.MensajeNotificacion);
    }

    [Fact]
    public async Task DistribuirExcedentes_MontoInvalido_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearMantenimiento(mediador, navigationStore);
        vm.MontoTotalExcedentes = 0m;

        await vm.DistribuirExcedentesCommand.ExecuteAsync(null);

        Assert.Equal(
            "El monto total a distribuir debe ser mayor a $ 0.00.",
            Assert.Single(vm.GetErrors("MontoTotalExcedentes")));
        Assert.False(vm.DistribuirExcedentesCommand.CanExecute(null));
    }

    [Fact]
    public async Task DistribuirExcedentes_Valido_LimpiaMontoYConfirma()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<DistribuirExcedentes>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<int>.Exitoso(12));
        mediador.Send(Arg.Any<ListarCuentasConExcedente>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<FilaExcedenteDto>>.Exitoso([]));
        using var navigationStore = new NavigationStore();
        var vm = CrearMantenimiento(mediador, navigationStore);
        vm.MontoTotalExcedentes = 1000m;

        await vm.DistribuirExcedentesCommand.ExecuteAsync(null);

        var confirmacion = Assert.IsType<ConfirmationDialogViewModel>(navigationStore.CurrentModalViewModel);
        await mediador.DidNotReceive().Send(Arg.Any<DistribuirExcedentes>(), Arg.Any<CancellationToken>());
        confirmacion.ConfirmCommand.Execute(null);
        for (var i = 0; i < 100 && string.IsNullOrWhiteSpace(navigationStore.MensajeNotificacion); i++)
            await Task.Delay(10);

        Assert.Contains("12 cuenta(s)", navigationStore.MensajeNotificacion, StringComparison.Ordinal);
        Assert.Null(vm.MontoTotalExcedentes);
    }

    [Fact]
    public async Task PagarDividendo_SinSeleccion_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearMantenimiento(mediador, navigationStore);
        vm.MediosPago.Add(Efectivo());
        vm.MedioPagoDividendoId = vm.MediosPago[0].Id;

        await vm.PagarDividendoCommand.ExecuteAsync(null);

        Assert.Equal(
            "Elija la cuenta para pagar la ganancia.",
            navigationStore.MensajeNotificacion);
    }

    [Fact]
    public void AvisoExcedentes_SegunLista_DescribePendientes()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearMantenimiento(mediador, navigationStore);

        Assert.Equal("No hay ganancias por cobrar.", vm.AvisoExcedentes);

        vm.CuentasConExcedente.Add(Fila());

        Assert.Contains("1 con ganancias disponibles", vm.AvisoExcedentes, StringComparison.Ordinal);
    }
}
