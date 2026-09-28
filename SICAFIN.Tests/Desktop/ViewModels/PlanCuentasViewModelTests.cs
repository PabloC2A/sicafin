using MediatR;
using NSubstitute;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Contabilidad;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class PlanCuentasViewModelTests
{
    private static PlanCuentasViewModel CrearPlan(IMediator mediador, NavigationStore navigationStore)
    {
        mediador.Send(Arg.Any<ListarPlanCuentas>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<CuentaDto>>.Exitoso([]));
        mediador.Send(Arg.Any<ListarMapeosContables>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<MapeoContableDto>>.Exitoso([]));
        mediador.Send(Arg.Any<ListarMapeosMediosPago>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<MapeoMedioPagoDto>>.Exitoso([]));
        mediador.Send(Arg.Any<ListarMediosPago>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<MedioPagoDto>>.Exitoso([]));
        return new PlanCuentasViewModel(mediador, new SesionActual(), navigationStore);
    }

    [Fact]
    public async Task CrearCuenta_SinDatos_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearPlan(mediador, navigationStore);
        vm.NuevaCuentaCodigo = "   ";
        vm.NuevaCuentaNombre = string.Empty;

        await vm.CrearCuentaCommand.ExecuteAsync(null);

        Assert.Equal(
            "Código y nombre de la cuenta son obligatorios (ej: 2.1.01.35.05).",
            navigationStore.NotificationMessage);
    }

    [Fact]
    public async Task CrearCuenta_Valida_LimpiaFormularioYConfirma()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<CrearCuentaContable>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        using var navigationStore = new NavigationStore();
        var vm = CrearPlan(mediador, navigationStore);
        vm.NuevaCuentaCodigo = "1.1.01.05.05";
        vm.NuevaCuentaNombre = "Caja general";

        await vm.CrearCuentaCommand.ExecuteAsync(null);

        Assert.Contains("creada", navigationStore.NotificationMessage, StringComparison.Ordinal);
        Assert.Equal(string.Empty, vm.NuevaCuentaCodigo);
        Assert.Equal(string.Empty, vm.NuevaCuentaNombre);
    }

    [Fact]
    public async Task DesactivarCuenta_PideConfirmacionPeligrosa()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearPlan(mediador, navigationStore);

        await vm.DesactivarCuentaCommand.ExecuteAsync("1.1.01.05.05");

        Assert.IsType<ConfirmationDialogViewModel>(navigationStore.CurrentModalViewModel);
    }

    [Fact]
    public async Task CrearMapeo_SinDatos_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearPlan(mediador, navigationStore);
        vm.NuevoMapeoOperacion = string.Empty;

        await vm.CrearMapeoCommand.ExecuteAsync(null);

        Assert.Equal(
            "Operación y cuentas debe/haber son obligatorias.",
            navigationStore.NotificationMessage);
    }
}
