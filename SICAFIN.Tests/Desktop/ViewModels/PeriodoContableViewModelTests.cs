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
        return new PeriodoContableViewModel(mediador, new SesionActual(), navigationStore, FechaFija.Defecto);
    }

    [Fact]
    public async Task CerrarPeriodo_PeriodoInvalido_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearPeriodo(mediador, navigationStore);
        vm.Mes = 13;

        await vm.CerrarPeriodoCommand.ExecuteAsync(null);

        Assert.Equal("Año o mes inválido para el cierre.", navigationStore.NotificationMessage);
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
    public async Task CerrarAgencia_SinSucursal_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearPeriodo(mediador, navigationStore);
        vm.SucursalId = Guid.Empty;

        await vm.CerrarAgenciaCommand.ExecuteAsync(null);

        Assert.Equal("Seleccione la agencia para el candado.", navigationStore.NotificationMessage);
    }

    [Fact]
    public async Task CerrarAgencia_SinFecha_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearPeriodo(mediador, navigationStore);
        vm.SucursalId = Guid.NewGuid();
        vm.FechaCierre = null;

        await vm.CerrarAgenciaCommand.ExecuteAsync(null);

        Assert.Equal("Seleccione la fecha del candado.", navigationStore.NotificationMessage);
    }

    [Fact]
    public async Task CerrarAgencia_Valida_ConfirmaCandado()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<RegistrarCierreContable>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        using var navigationStore = new NavigationStore();
        var vm = CrearPeriodo(mediador, navigationStore);
        vm.SucursalId = Guid.NewGuid();
        vm.FechaCierre = new DateTime(2026, 9, 30);

        await vm.CerrarAgenciaCommand.ExecuteAsync(null);

        Assert.Equal("Candado al 2026-09-30 registrado.", navigationStore.NotificationMessage);
    }

    [Fact]
    public async Task AbrirPeriodo_PeriodoInvalido_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearPeriodo(mediador, navigationStore);
        vm.Anio = 1999;

        await vm.AbrirPeriodoCommand.ExecuteAsync(null);

        Assert.Equal("Año o mes inválido para reabrir.", navigationStore.NotificationMessage);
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
