using MediatR;
using NSubstitute;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Contabilidad;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class AsientoManualViewModelTests
{
    private static AsientoManualViewModel CrearAsiento(IMediator mediador, NavigationStore navigationStore)
        => new(mediador, new SesionActual(), navigationStore, FechaFija.Defecto);

    private static void CompletarPartidasBalanceadas(AsientoManualViewModel vm)
    {
        vm.Lineas.Clear();
        vm.Lineas.Add(new SICAFIN.Desktop.Controls.Accounting.JournalEntryLine
            { AccountCode = "1.1.01.05.05", Debit = 100m });
        vm.Lineas.Add(new SICAFIN.Desktop.Controls.Accounting.JournalEntryLine
            { AccountCode = "2.1.01.35.05", Credit = 100m });
    }

    [Fact]
    public void Ctor_FechaPorDefecto_EsHoyOperativo()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearAsiento(mediador, navigationStore);

        Assert.Equal(FechaFija.Defecto.Ahora.Date, vm.Fecha);
    }

    [Fact]
    public async Task Registrar_SinFecha_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearAsiento(mediador, navigationStore);
        vm.Fecha = null;
        vm.Detalle = "Ajuste";

        await vm.RegistrarCommand.ExecuteAsync(null);

        Assert.Equal(
            "Seleccione la fecha del asiento.",
            Assert.Single(vm.GetErrors("Fecha")));
        Assert.False(vm.RegistrarCommand.CanExecute(null));
    }

    [Fact]
    public async Task Registrar_SinDetalle_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearAsiento(mediador, navigationStore);
        vm.Detalle = "   ";

        await vm.RegistrarCommand.ExecuteAsync(null);

        Assert.Equal(
            "El detalle es obligatorio.",
            Assert.Single(vm.GetErrors("Detalle")));
    }

    [Fact]
    public async Task Registrar_Desbalanceado_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearAsiento(mediador, navigationStore);
        vm.Detalle = "Ajuste";
        vm.Lineas.Clear();
        vm.Lineas.Add(new SICAFIN.Desktop.Controls.Accounting.JournalEntryLine
            { AccountCode = "1.1.01.05.05", Debit = 100m });
        vm.Lineas.Add(new SICAFIN.Desktop.Controls.Accounting.JournalEntryLine
            { AccountCode = "2.1.01.35.05", Credit = 60m });

        await vm.RegistrarCommand.ExecuteAsync(null);

        Assert.Contains("no balancea", navigationStore.NotificationMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Registrar_Balanceado_ConfirmaPublicacion()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<RegistrarAsientoManual>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<int>.Exitoso(42));
        using var navigationStore = new NavigationStore();
        var vm = CrearAsiento(mediador, navigationStore);
        vm.Detalle = "Ajuste de apertura";
        CompletarPartidasBalanceadas(vm);

        await vm.RegistrarCommand.ExecuteAsync(null);

        Assert.Contains("publicado", navigationStore.NotificationMessage, StringComparison.Ordinal);
    }
}
