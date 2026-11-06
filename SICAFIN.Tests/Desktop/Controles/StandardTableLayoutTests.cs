using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Desktop.Controls;
using SICAFIN.Desktop.Controls.Tables;
using SICAFIN.Desktop.Presentation.Pagination;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class StandardTableLayoutTests
{
    [Theory]
    [InlineData(420)]
    [InlineData(900)]
    public void Paginador_ConMuchosRegistrosMantieneVisiblesLosNumerosYLimites(double ancho)
        => HeadlessAvalonia.Ejecutar(() =>
    {
        var paginador = new PaginadorLista<int>(1);
        paginador.EstablecerFuente(Enumerable.Range(1, 100_005));
        paginador.GoToPageCommand.Execute(100_000);
        var pie = new PaginationControl { DataContext = paginador };
        var window = new Window { Width = ancho, Height = 300, Content = pie };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var numeros = pie.GetVisualDescendants().OfType<Button>().Where(b => b.Content is int).ToArray();
            Assert.Equal(5, numeros.Length);
            Assert.Contains(numeros, b => Equals(b.Content, 100_000));
            foreach (var boton in pie.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible))
            {
                var x = boton.TranslatePoint(default, pie)!.Value.X;
                Assert.True(x >= -1 && x + boton.Bounds.Width <= pie.Bounds.Width + 1,
                    $"La página {boton.Content} queda fuera del paginador de {pie.Bounds.Width}px.");
            }
        }
        finally { window.Close(); }
    });

    [Theory]
    [InlineData(420)]
    [InlineData(600)]
    [InlineData(1100)]
    public void EncabezadoYPie_UsanColoresDeMarcaYLaPaginacionSigueFuncionando(double ancho)
        => HeadlessAvalonia.Ejecutar(() =>
    {
        var encabezado = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
        var titulo = new TextBlock { Text = "SOCIO", Classes = { "entity-list-header" } };
        var acciones = new TextBlock { Text = "ACCIONES", Classes = { "micro-header" } };
        Grid.SetColumn(acciones, 1);
        encabezado.Children.Add(titulo); encabezado.Children.Add(acciones);
        var paginador = new PaginadorLista<int>(8);
        paginador.EstablecerFuente(Enumerable.Range(1, 80));
        var pie = new PaginationControl { DataContext = paginador };
        var tabla = new StandardTable { Header = encabezado, Rows = new TextBlock { Text = "Fila" }, Footer = pie, ContentMinWidth = 900 };
        var window = new Window { Width = ancho, Height = 400, Content = tabla, RequestedThemeVariant = ThemeVariant.Light };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var viewport = tabla.FindControl<ScrollViewer>("TableViewport")!;
            var franja = tabla.GetVisualDescendants().OfType<Border>().Single(b => b.Classes.Contains("table-header"));
            Assert.Equal(Color.Parse("#1B4965"), Assert.IsAssignableFrom<ISolidColorBrush>(franja.Background).Color);
            Assert.Equal(Colors.White, Assert.IsAssignableFrom<ISolidColorBrush>(titulo.Foreground).Color);
            Assert.Equal(Colors.White, Assert.IsAssignableFrom<ISolidColorBrush>(acciones.Foreground).Color);
            Assert.True(pie.IsEffectivelyVisible);
            Assert.DoesNotContain(pie, viewport.GetVisualDescendants());
            var anterior = pie.FindControl<Button>("PreviousPageButton")!;
            var siguiente = pie.FindControl<Button>("NextPageButton")!;
            Assert.Equal(44, anterior.Bounds.Width);
            Assert.Equal(anterior.Bounds.Width, siguiente.Bounds.Width);
            Assert.Equal(anterior.Bounds.Height, siguiente.Bounds.Height);
            Assert.Equal("Página anterior", Avalonia.Automation.AutomationProperties.GetName(anterior));
            Assert.Equal("Página siguiente", Avalonia.Automation.AutomationProperties.GetName(siguiente));
            Assert.False(anterior.IsEnabled);
            Assert.True(siguiente.IsEnabled);
            foreach (var boton in pie.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible))
            {
                var posicion = boton.TranslatePoint(default, pie)!.Value;
                Assert.InRange(posicion.X, -1, pie.Bounds.Width);
                var accionesPanel = pie.FindControl<WrapPanel>("PageActions")!;
                Assert.True(posicion.X + boton.Bounds.Width <= pie.Bounds.Width + 1,
                    $"Botón {Avalonia.Automation.AutomationProperties.GetName(boton)}: inicio {posicion.X}, ancho {boton.Bounds.Width}, pie {pie.Bounds.Width}, panel {accionesPanel.Bounds}, columna {Grid.GetColumn(accionesPanel)}, fila {Grid.GetRow(accionesPanel)}.");
            }
            siguiente.Command!.Execute(null);
            Assert.Equal(2, paginador.CurrentPage);
            Assert.Equal(9, paginador.ShowingFrom);
            Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.True(anterior.IsEnabled);
            paginador.GoToPageCommand.Execute(10);
            Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.False(siguiente.IsEnabled);
            pie.IsVisible = false; Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.False(pie.IsEffectivelyVisible);
            Assert.False(tabla.FindControl<Border>("FooterContainer")!.IsVisible);
            pie.IsVisible = true; Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.True(tabla.FindControl<Border>("FooterContainer")!.IsVisible);
            window.Width = 1500; Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.Equal(0, Grid.GetRow(pie.FindControl<WrapPanel>("PageActions")!));
            window.RequestedThemeVariant = ThemeVariant.Dark;
            Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.Equal(Color.Parse("#173B50"), Assert.IsAssignableFrom<ISolidColorBrush>(franja.Background).Color);
            Assert.Equal(Colors.White, Assert.IsAssignableFrom<ISolidColorBrush>(titulo.Foreground).Color);
        }
        finally { window.Close(); }
    });

    [Fact]
    public void TablaCrud_PropagaEncabezadoYPaginacionAlComponenteCompartido()
        => HeadlessAvalonia.Ejecutar(() =>
    {
        var titulo = new TextBlock { Text = "NOMBRE", Classes = { "entity-list-header" } };
        var pie = new PaginationControl { DataContext = new PaginadorLista<int>() };
        var crud = new CrudTable { TableHeader = titulo, TableRows = new TextBlock { Text = "Fila" }, TableFooter = pie };
        var window = new Window { Width = 800, Height = 400, Content = crud };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.True(pie.IsEffectivelyVisible);
            Assert.Equal(Colors.White, Assert.IsAssignableFrom<ISolidColorBrush>(titulo.Foreground).Color);
        }
        finally { window.Close(); }
    });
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
            Assert.False(table.FindControl<Border>("FooterContainer")!.IsVisible);
        }
        finally { window.Close(); }
    });
}
