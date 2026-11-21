using MediatR;
using NSubstitute;
using SICAFIN.Application.Reporting;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Reportes;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class ReportesViewModelTests
{
    internal static SesionActual SesionConReportes() => ContabilidadFase8Datos.Sesion(
        Permisos.ReportesVer, Permisos.ContabilidadConsultar, Permisos.CreditosConsultar);

    private static ReportesViewModel CrearReportes(IMediator mediador, NavigationStore navigationStore)
        => new(mediador, Substitute.For<IServicioReportes>(), navigationStore, FechaFija.Defecto, SesionConReportes());

    [Fact]
    public async Task Catalogo_ActualizaAccionesPorPermisoYEvitaConsultasDenegadas()
    {
        var mediador = Substitute.For<IMediator>();
        using var nav = new NavigationStore();
        var sesion = new SesionActual();
        var vm = new ReportesViewModel(mediador, Substitute.For<IServicioReportes>(), nav, FechaFija.Defecto, sesion);
        var identidad = SesionConReportes().Sesion!;
        vm.Activar();
        try
        {
            VerificarAcciones(false, false);

            sesion.Iniciar(identidad with { Permisos = [Permisos.ReportesVer] });
            VerificarAcciones(false, false);
            await vm.GenerarLibroPdfCommand.ExecuteAsync(null);
            await vm.GenerarBalanceExcelCommand.ExecuteAsync(null);
            await vm.GenerarCarteraPdfCommand.ExecuteAsync(null);
            Assert.Empty(mediador.ReceivedCalls());

            sesion.Iniciar(identidad with { Permisos = [Permisos.ReportesVer, Permisos.ContabilidadConsultar] });
            VerificarAcciones(true, false);

            sesion.Iniciar(identidad with { Permisos = [Permisos.ReportesVer, Permisos.CreditosConsultar] });
            VerificarAcciones(false, true);

            sesion.Iniciar(identidad);
            VerificarAcciones(true, true);

            sesion.Cerrar();
            VerificarAcciones(false, false);
        }
        finally
        {
            vm.Desactivar();
        }

        void VerificarAcciones(bool contables, bool cartera)
        {
            Assert.Equal(contables, vm.GenerarLibroPdfCommand.CanExecute(null));
            Assert.Equal(contables, vm.GenerarLibroExcelCommand.CanExecute(null));
            Assert.Equal(contables, vm.GenerarBalancePdfCommand.CanExecute(null));
            Assert.Equal(contables, vm.GenerarBalanceExcelCommand.CanExecute(null));
            Assert.Equal(cartera, vm.GenerarCarteraPdfCommand.CanExecute(null));
        }
    }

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

        Assert.Equal("Elija el período a consultar.", navigationStore.MensajeNotificacion);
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

        Assert.Equal("La fecha inicial no puede ser mayor a la final.", navigationStore.MensajeNotificacion);
    }

    [Fact]
    public async Task GenerarBalancePdf_PeriodoInvalido_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearReportes(mediador, navigationStore);
        vm.Anio = 1999;

        await vm.GenerarBalancePdfCommand.ExecuteAsync(null);

        Assert.Equal("Elija un año y mes válidos.", navigationStore.MensajeNotificacion);
    }
}
