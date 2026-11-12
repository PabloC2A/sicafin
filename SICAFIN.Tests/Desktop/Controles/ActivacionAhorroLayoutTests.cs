using Avalonia.Controls;
using Avalonia.Threading;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;
using SICAFIN.Desktop.Views.Captaciones.Ahorros;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class ActivacionAhorroLayoutTests
{
    [Theory]
    [InlineData(720)]
    [InlineData(1280)]
    public void ActivacionVisible_SeMideSinModificarCeldasDuranteLayout(int ancho) => HeadlessAvalonia.Ejecutar(() =>
    {
        using var nav = new NavigationStore();
        var vm = new AhorroSolicitudesViewModel(Substitute.For<IMediator>(), new SesionActual(), nav);
        vm.SolicitudSeleccionada = new(new CuentaAhorroDto(Guid.NewGuid(), "AHO-01-000001", Guid.NewGuid(),
            Guid.NewGuid(), Guid.NewGuid(), 3m, 0m, "Aprobada", new(2026, 10, 3), new(2026, 10, 3), null, null, []), "Ahorro");
        var view = new AhorroSolicitudesView { DataContext = vm };
        var window = new Window { Width = ancho, Height = 900, Content = new ScrollViewer { Content = view } };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            window.Width = ancho == 720 ? 1280 : 720;
            window.UpdateLayout(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.True(view.Bounds.Width > 0);
            Assert.True(vm.PreparandoActivacion);
        }
        finally { window.Close(); vm.Desactivar(); }
    });
}
