using MediatR;
using NSubstitute;
using SICAFIN.Application.Reporting;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Reportes;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class ReportesViewModelTests
{
    private static ReportesViewModel CrearReportes(IMediator mediador, NavigationStore navigationStore)
        => new(mediador, Substitute.For<IServicioReportes>(), navigationStore, FechaFija.Defecto);

    [Fact]
    public void Ctor_RangoPorDefecto_EsMesOperativo()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearReportes(mediador, navigationStore);

        Assert.Equal(new DateTime(FechaFija.Defecto.Hoy.Year, FechaFija.Defecto.Hoy.Month, 1), vm.Desde);
        Assert.Equal(FechaFija.Defecto.Ahora.Date, vm.Hasta);
        Assert.Equal(FechaFija.Defecto.Hoy.Year, vm.Anio);
    }

    [Fact]
    public async Task GenerarLibroPdf_SinRango_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearReportes(mediador, navigationStore);
        vm.Desde = null;
        vm.Hasta = null;

        await vm.GenerarLibroPdfCommand.ExecuteAsync(null);

        Assert.Equal("Seleccione el rango de fechas del libro.", navigationStore.NotificationMessage);
    }

    [Fact]
    public async Task GenerarLibroExcel_RangoInvertido_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearReportes(mediador, navigationStore);
        vm.Desde = new DateTime(2026, 9, 30);
        vm.Hasta = new DateTime(2026, 9, 1);

        await vm.GenerarLibroExcelCommand.ExecuteAsync(null);

        Assert.Equal("La fecha inicial no puede ser mayor a la final.", navigationStore.NotificationMessage);
    }

    [Fact]
    public async Task GenerarBalancePdf_PeriodoInvalido_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearReportes(mediador, navigationStore);
        vm.Anio = 1999;

        await vm.GenerarBalancePdfCommand.ExecuteAsync(null);

        Assert.Equal("Año o mes inválido para el balance.", navigationStore.NotificationMessage);
    }
}
