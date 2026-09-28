using MediatR;
using NSubstitute;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Application.Reporting;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Contabilidad;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class BalanceViewModelTests
{
    private static BalanceLineaDto Linea(string codigo, decimal deudor, decimal acreedor) => new(
        CuentaCodigo: codigo, CuentaNombre: "Cuenta " + codigo,
        Debe: deudor, Haber: acreedor, SaldoDeudor: deudor, SaldoAcreedor: acreedor);

    private static BalanceViewModel CrearBalance(
        IMediator mediador, NavigationStore navigationStore, IReadOnlyList<BalanceLineaDto>? lineas = null)
    {
        mediador.Send(Arg.Any<ConsultarBalanceComprobacion>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<BalanceLineaDto>>.Exitoso(lineas ?? []));
        return new BalanceViewModel(
            mediador, new SesionActual(), Substitute.For<IServicioReportes>(),
            navigationStore, FechaFija.Defecto);
    }

    private static async Task EsperarBalanceAsync(BalanceViewModel vm, int esperadas)
    {
        for (int i = 0; i < 200 && vm.Balance.Count != esperadas; i++)
        {
            await Task.Delay(25);
        }
    }

    [Fact]
    public void Ctor_InicializaPeriodoConFechaOperativa()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearBalance(mediador, navigationStore);

        Assert.Equal(FechaFija.Defecto.Hoy.Year, vm.Anio);
        Assert.Equal(FechaFija.Defecto.Hoy.Month, vm.Mes);
    }

    [Fact]
    public async Task Consultar_PeriodoInvalido_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearBalance(mediador, navigationStore);
        vm.Anio = 1999;

        await vm.ConsultarCommand.ExecuteAsync(null);

        Assert.Equal(
            "Año o mes inválido para el balance.",
            Assert.Single(vm.GetErrors("Anio")));
        Assert.False(vm.ConsultarCommand.CanExecute(null));
    }

    [Fact]
    public async Task Consultar_Exito_PueblaLineasYTotales()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearBalance(mediador, navigationStore,
            [Linea("1.1.01", 1000m, 0m), Linea("2.1.01", 0m, 1000m)]);
        await EsperarBalanceAsync(vm, esperadas: 2);

        Assert.Equal(2, vm.Balance.Count);
        Assert.Equal(1000m, vm.TotalDeudor);
        Assert.Equal(1000m, vm.TotalAcreedor);
    }

    [Fact]
    public async Task ExportarExcel_SinSaldos_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearBalance(mediador, navigationStore, lineas: []);
        await EsperarBalanceAsync(vm, esperadas: 0);

        await vm.ExportarExcelCommand.ExecuteAsync(null);

        Assert.Equal(
            "Nada por exportar. Consulte primero un período con saldos.",
            navigationStore.NotificationMessage);
    }
}
