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
    [Fact]
    public async Task RecargarNombres_AlSalirDescartaErrorTardio()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<SICAFIN.Application.Contabilidad.Consultas.ListarPlanCuentas>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<SICAFIN.Application.Contabilidad.Dtos.CuentaDto>>.Exitoso([]));
        using var navegacion = new NavigationStore();
        var vm = CrearAsiento(mediador, navegacion);
        await vm.CargaActual;
        var pendiente = new TaskCompletionSource<Resultado<IReadOnlyList<SICAFIN.Application.Contabilidad.Dtos.CuentaDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var tokenConsulta = CancellationToken.None;
        mediador.Send(Arg.Any<SICAFIN.Application.Contabilidad.Consultas.ListarPlanCuentas>(), Arg.Any<CancellationToken>()).Returns(info =>
        {
            tokenConsulta = info.Arg<CancellationToken>();
            return pendiente.Task;
        });
        var carga = vm.CargarNombresCuentasCommand.ExecuteAsync(null);
        var ayuda = vm.AyudaCuentas;
        vm.Desactivar();
        Assert.True(tokenConsulta.IsCancellationRequested);
        pendiente.SetException(new InvalidOperationException("Respuesta anterior"));
        await carga;
        Assert.False(vm.CargandoCuentas);
        Assert.Equal(ayuda, vm.AyudaCuentas);
        Assert.False(navegacion.HayNotificacionAbierta);
    }

    private static AsientoManualViewModel CrearAsiento(IMediator mediador, NavigationStore navigationStore)
        => new(mediador, ContabilidadFase8Datos.Sesion(), navigationStore, FechaFija.Defecto);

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
            "Elija la fecha del registro.",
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
            "Escriba el detalle.",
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

        Assert.Contains("no cuadra", navigationStore.MensajeNotificacion, StringComparison.OrdinalIgnoreCase);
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

        Assert.Contains("publicado", navigationStore.MensajeNotificacion, StringComparison.Ordinal);
    }
}
