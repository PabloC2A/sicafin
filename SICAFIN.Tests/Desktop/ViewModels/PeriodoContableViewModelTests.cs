using MediatR;
using NSubstitute;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Contabilidad;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class PeriodoContableViewModelTests
{
    private static PeriodoContableViewModel CrearPeriodo(IMediator mediador, NavigationStore navigationStore)
    {
        mediador.Send(Arg.Any<ListarSucursales>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<SucursalDto>>.Exitoso([]));
        return new PeriodoContableViewModel(mediador, ContabilidadFase8Datos.Sesion(), navigationStore, FechaFija.Defecto);
    }

    [Fact]
    public async Task CerrarPeriodo_PeriodoInvalido_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearPeriodo(mediador, navigationStore);
        vm.Mes = 13;

        await vm.CerrarPeriodoCommand.ExecuteAsync(null);

        Assert.Equal(
            "Elija un año y mes válidos.",
            Assert.Single(vm.GetErrors("Mes")));
        Assert.False(vm.CerrarPeriodoCommand.CanExecute(null));
    }

    [Fact]
    public async Task CerrarPeriodo_Valido_PideConfirmacionPeligrosa()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearPeriodo(mediador, navigationStore);

        await vm.CerrarPeriodoCommand.ExecuteAsync(null);

        Assert.IsType<ConfirmationDialogViewModel>(navigationStore.CurrentModalViewModel);
    }

    [Fact]
    public async Task CerrarAgencia_SinSucursal_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearPeriodo(mediador, navigationStore);
        vm.SucursalId = Guid.Empty;

        await vm.CerrarAgenciaCommand.ExecuteAsync(null);

        Assert.Equal(
            "Elija la sucursal para el cierre.",
            Assert.Single(vm.GetErrors("SucursalId")));
    }

    [Fact]
    public async Task CerrarAgencia_SinFecha_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearPeriodo(mediador, navigationStore);
        vm.SucursalId = Guid.NewGuid();
        vm.FechaCierre = null;

        await vm.CerrarAgenciaCommand.ExecuteAsync(null);

        Assert.Equal(
            "Elija la fecha del cierre.",
            Assert.Single(vm.GetErrors("FechaCierre")));
    }

    [Fact]
    public async Task CerrarAgencia_Valida_ConfirmaCandado()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<RegistrarCierreContable>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        using var navigationStore = new NavigationStore();
        var vm = CrearPeriodo(mediador, navigationStore);
        var agencia = ContabilidadFase8Datos.Agencia(); vm.Sucursales.Add(agencia);
        vm.SucursalId = agencia.Id;
        vm.FechaCierre = new DateTime(2026, 9, 30);

        await vm.CerrarAgenciaCommand.ExecuteAsync(null);

        var dialogo = Assert.IsType<ConfirmationDialogViewModel>(navigationStore.CurrentModalViewModel);
        await ContabilidadFase8Datos.Confirmar(dialogo, () => vm.IsBusy);
        Assert.Equal("Cierre al 2026-09-30 registrado.", navigationStore.MensajeNotificacion);
    }

    [Fact]
    public async Task AbrirPeriodo_PeriodoInvalido_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearPeriodo(mediador, navigationStore);
        vm.Anio = 1999;

        await vm.AbrirPeriodoCommand.ExecuteAsync(null);

        Assert.Equal(
            "Elija un año y mes válidos.",
            Assert.Single(vm.GetErrors("Anio")));
    }

    [Fact]
    public async Task AbrirPeriodo_Valido_PideConfirmacion()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearPeriodo(mediador, navigationStore);

        await vm.AbrirPeriodoCommand.ExecuteAsync(null);

        Assert.IsType<ConfirmationDialogViewModel>(navigationStore.CurrentModalViewModel);
    }
}
