using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Inicio;
using SICAFIN.Desktop.Views.Inicio;
using SICAFIN.Tests.Desktop.ViewModels;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class InicioFinancieroLayoutTests
{
    [Theory]
    [InlineData(720, false)]
    [InlineData(1280, true)]
    public Task MayoresAhorrosAlineadosConNombresLargosYResumenVisible(int ancho, bool oscuro) => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        using var nav = new NavigationStore();
        var vm = new InicioViewModel(InicioFinancieroViewModelTests.Mediador(), nav, FechaFija.Defecto, InicioFinancieroViewModelTests.SesionCompleta()); await vm.CargaActual;
        vm.Complementarios.PublicarProyeccion(new(-1234567.89m, -176366.84m, 25,
            new(2026, 10, 14), new(2026, 11, 12), new(2026, 11, 20)), 1000m);
        var view = new InicioView { DataContext = vm };
        var window = new Window { Width = ancho, Height = 900, RequestedThemeVariant = oscuro ? ThemeVariant.Dark : ThemeVariant.Light, Content = new ScrollViewer { Content = view } };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var cabecera = view.FindControl<Grid>("MayoresAhorrosCabecera")!;
            var filas = view.FindControl<ItemsControl>("MayoresAhorrosFilas")!.GetVisualDescendants().OfType<Grid>()
                .Where(g => g.ColumnDefinitions.Count == 3).ToArray();
            Assert.Equal(2, filas.Length);
            Assert.All(filas, fila =>
            {
                for (var i = 0; i < 3; i++) Assert.InRange(Math.Abs(cabecera.ColumnDefinitions[i].ActualWidth - fila.ColumnDefinitions[i].ActualWidth), 0, 1);
            });
            Assert.InRange(view.Bounds.Width, 1, window.ClientSize.Width + 1);
            Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "$150.00");
            if (ancho == 720)
            {
                var producto = Assert.Single(view.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "Crédito para emprendimiento y mejora de vivienda");
                Assert.True(producto.Bounds.Height > 25, "El nombre del producto debe ocupar varias líneas y verse completo.");
            }
            Assert.Equal(12, vm.Complementarios.Desembolsos.Length);
        }
        finally { window.Close(); vm.Desactivar(); }
    });
}
