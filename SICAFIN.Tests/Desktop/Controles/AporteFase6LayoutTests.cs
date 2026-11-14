using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MediatR;
using NSubstitute;
using SICAFIN.Desktop.Controls;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Captaciones.Aportes;
using SICAFIN.Desktop.Views.Captaciones.Aportes;
using SICAFIN.Tests.Desktop.ViewModels;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class AporteFase6LayoutTests
{
    [Theory]
    [InlineData(720)]
    [InlineData(1280)]
    [InlineData(1600)]
    public void TablaDeDividendos_ConservaColumnasYAccionesSinDesbordarPagina(int ancho) => HeadlessAvalonia.Ejecutar(() =>
    {
        using var nav = new NavigationStore();
        var vm = new AporteMantenimientoViewModel(Substitute.For<IMediator>(), AporteFase6Datos.Sesion(), nav, FechaFija.Defecto)
        { Cuenta = AporteFase6Datos.Cuenta() };
        vm.CuentasConExcedente.Add(AporteFase6Datos.Fila() with { Titular = "María Fernanda del Carmen Benalcázar Villavicencio" });
        var view = new AporteMantenimientoView { DataContext = vm };
        var window = new Window { Width = ancho, Height = 1000, Content = new ScrollViewer { Content = view } };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var table = Assert.Single(view.GetVisualDescendants().OfType<StandardTable>());
            var header = Assert.IsType<Grid>(table.Header);
            var rows = Assert.IsType<ItemsControl>(table.Rows);
            var row = Assert.Single(rows.GetVisualDescendants().OfType<Grid>(), g => g.ColumnDefinitions.Count == 5);
            for (var i = 0; i < 5; i++) Assert.InRange(Math.Abs(header.ColumnDefinitions[i].ActualWidth - row.ColumnDefinitions[i].ActualWidth), 0, 1);
            var buttons = row.GetVisualDescendants().OfType<Button>().Where(b => b.IsVisible).ToArray();
            Assert.Equal(2, buttons.Length);
            Assert.Equal(buttons[0].Bounds.Size, buttons[1].Bounds.Size);
            Assert.True(buttons[0].Bounds.Width >= 32);
            Assert.InRange(view.Bounds.Width, 1, window.ClientSize.Width + 1);
        }
        finally { window.Close(); }
    });
}
