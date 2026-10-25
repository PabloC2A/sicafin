using Avalonia.Controls;
using Avalonia.Threading;
using SICAFIN.Desktop.Controls;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class StandardTableLayoutTests
{
    [Theory]
    [InlineData(5, 800, 1000)]
    [InlineData(7, 900, 1200)]
    public void ColumnasFlexibles_NoImponenDoscientosVeintePixelesCadaUna(int columnas, double minimo, double ancho)
        => HeadlessAvalonia.Ejecutar(() =>
    {
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions(string.Join(",", Enumerable.Repeat("*", columnas))), ColumnSpacing = 16 };
        for (var i = 0; i < columnas; i++)
        {
            var text = new TextBlock { Text = "Columna " + i };
            Grid.SetColumn(text, i); header.Children.Add(text);
        }
        var table = new StandardTable { Header = header, ContentMinWidth = minimo };
        var window = new Window { Width = ancho, Height = 300, Content = table };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var viewport = table.FindControl<ScrollViewer>("TableViewport")!;
            Assert.Equal(minimo, table.ContentMinWidth);
            Assert.InRange(viewport.Extent.Width - viewport.Viewport.Width, -1, 1);
        }
        finally { window.Close(); }
    });
}
