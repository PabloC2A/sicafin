using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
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
    [InlineData(1600)]
    public void SolicitudesConTitularLargo_AlineanColumnasYAccionesUniformes(int ancho) => HeadlessAvalonia.Ejecutar(() =>
    {
        using var nav = new NavigationStore();
        var vm = new AhorroSolicitudesViewModel(Substitute.For<IMediator>(), new SesionActual(), nav);
        var fila = new SolicitudAhorroFila(new CuentaAhorroDto(Guid.NewGuid(), "AHO-01-000100", Guid.NewGuid(),
            Guid.NewGuid(), Guid.NewGuid(), 3m, 0m, "PendienteAprobacion", new(2026, 10, 3), new(2026, 10, 3), null, null, []),
            "Ahorro Programado", "María Fernanda del Carmen Benalcázar Villavicencio");
        vm.Paginador.EstablecerFuente([fila]);
        var view = new AhorroSolicitudesView { DataContext = vm };
        var window = new Window { Width = ancho, Height = 1000, Content = new ScrollViewer { Content = view } };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var header = view.FindControl<Grid>("SolicitudesHeader")!;
            var row = Assert.Single(view.GetVisualDescendants().OfType<Grid>(), g => g.Name == "SolicitudRow");
            for (var i = 0; i < 6; i++) Assert.InRange(Math.Abs(header.ColumnDefinitions[i].ActualWidth - row.ColumnDefinitions[i].ActualWidth), 0, 1);
            var actions = row.GetVisualDescendants().OfType<Button>().Where(b => b.IsVisible).ToArray();
            Assert.Equal(4, actions.Length);
            Assert.All(actions, b => { Assert.Equal(actions[0].Bounds.Size, b.Bounds.Size); Assert.True(b.Bounds.Width >= 32); });
            Assert.InRange(view.Bounds.Width, 1, window.ClientSize.Width + 1);
        }
        finally { window.Close(); vm.Desactivar(); }
    });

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
            var medio = view.FindControl<ComboBox>("MedioPagoActivacion")!;
            Assert.InRange(Math.Abs(medio.Bounds.Width - ((Control)medio.Parent!).Bounds.Width), 0, 1);
        }
        finally { window.Close(); vm.Desactivar(); }
    });
}
