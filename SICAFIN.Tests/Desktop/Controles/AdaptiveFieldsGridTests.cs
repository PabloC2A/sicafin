using Avalonia.Controls;
using Avalonia.Threading;
using SICAFIN.Desktop.Controls.Layout;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class AdaptiveFieldsGridTests
{
    [Fact]
    public void TarjetaOculta_NoReservaColumnaYReaparecerReorganiza() => HeadlessAvalonia.Ejecutar(() =>
    {
        var cierre = new Border { Height = 100, IsVisible = false };
        var reparto = new Border { Height = 100 };
        var grid = new AdaptiveFieldsGrid { CollapseWidth = 1000 };
        grid.Children.Add(cierre); grid.Children.Add(reparto);
        var window = new Window { Width = 1400, Height = 400, Content = grid };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.Single(grid.ColumnDefinitions);
            Assert.Equal(0, Grid.GetColumn(reparto));
            Assert.Equal(grid.Bounds.Width, reparto.Bounds.Width, 1);
            cierre.IsVisible = true;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.Equal(2, grid.ColumnDefinitions.Count);
            Assert.Equal(0, Grid.GetColumn(cierre));
            Assert.Equal(1, Grid.GetColumn(reparto));
            Assert.Equal(cierre.Bounds.Width, reparto.Bounds.Width, 1);
            cierre.IsVisible = false;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.Single(grid.ColumnDefinitions);
            Assert.Equal(grid.Bounds.Width, reparto.Bounds.Width, 1);
        }
        finally { window.Close(); }
    });

    [Fact]
    public void QuitarControl_LiberaSuSuscripcionYElEspacio() => HeadlessAvalonia.Ejecutar(() =>
    {
        var grid = new AdaptiveFieldsGrid();
        var primero = new Border(); var segundo = new Border();
        grid.Children.Add(primero); grid.Children.Add(segundo);
        grid.Children.Remove(primero);
        primero.IsVisible = false;
        Assert.Single(grid.ColumnDefinitions);
        Assert.Equal(0, Grid.GetColumn(segundo));
    });
}
