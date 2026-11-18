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
    [InlineData(1280, false)]
    [InlineData(1600, false)]
    [InlineData(720, true)]
    [InlineData(1280, true)]
    [InlineData(1600, true)]
    public Task Atrasos_ConservaColumnasAlineadasYAnchoLegible_SinAccesosRapidos(int ancho, bool oscuro)
        => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        using var nav = new NavigationStore();
        var vm = new InicioViewModel(InicioFinancieroViewModelTests.Mediador(), nav, FechaFija.Defecto,
            CreditoFase7Datos.Sesion(SICAFIN.Domain.Seguridad.Permisos.CreditosConsultar));
        await vm.CargaActual;
        vm.BarrasMora = [new("Más de 90 días", 3990.91, "$3,990.91", "#8FA4BC")
            { Cantidad = 3, Porcentaje = 7.8, TextoPorcentaje = "7.8 %" }];
        var vista = new InicioView { DataContext = vm };
        var ventana = new Window { Width = ancho, Height = 900, RequestedThemeVariant = oscuro ? ThemeVariant.Dark : ThemeVariant.Light,
            Content = new ScrollViewer { Content = vista } };
        try
        {
            ventana.Show(); Dispatcher.UIThread.RunJobs(); ventana.UpdateLayout();
            Assert.Null(vista.FindControl<ItemsControl>("AccesosInicio"));
            var panel = vista.FindControl<Border>("MoraPanel")!;
            Assert.InRange(panel.Bounds.Width, 1, Math.Min(1040, ventana.ClientSize.Width));
            var cabecera = vista.FindControl<Grid>("MoraCabecera")!;
            var fila = vista.FindControl<ItemsControl>("MoraFilas")!.GetVisualDescendants().OfType<Grid>()
                .Single(g => g.ColumnDefinitions.Count == 4);
            for (var i = 0; i < 4; i++)
                Assert.InRange(Math.Abs(cabecera.ColumnDefinitions[i].ActualWidth - fila.ColumnDefinitions[i].ActualWidth), 0, 1);
            Assert.InRange(cabecera.ColumnDefinitions[2].ActualWidth, 120, 180);
            Assert.Contains(vista.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "$3,990.91");
        }
        finally { ventana.Close(); vm.Desactivar(); }
    });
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
