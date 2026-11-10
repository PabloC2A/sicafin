using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using SICAFIN.Desktop.Controls.Navigation;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.ViewModels;

namespace SICAFIN.Tests.Desktop;

public sealed class SidebarNavigationResponsivenessTests
{
    [Theory]
    [InlineData(768, false)]
    [InlineData(768, true)]
    [InlineData(600, false)]
    [InlineData(600, true)]
    public void MenuFlotante_MantieneVisibleElPieEnAmbosEstados(int alto, bool contraido) => HeadlessAvalonia.Ejecutar(() =>
    {
        var vm = new SidebarViewModel("Un usuario con nombre largo para comprobar el espacio", "Administrador", _ => true);
        vm.IsCollapsed = contraido;
        var sidebar = new Sidebar { DataContext = vm };
        var window = new Window { Width = 1366, Height = alto, Content = sidebar };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var footer = sidebar.FindControl<StackPanel>("SidebarFooter")!;
            var fin = footer.TranslatePoint(new Point(0, footer.Bounds.Height), sidebar)!.Value;
            Assert.True(footer.IsVisible);
            Assert.InRange(fin.Y, 0, sidebar.Bounds.Height);
            Assert.Equal(contraido, vm.IsCollapsed);
        }
        finally { window.Close(); }
    });

    [Fact]
    public void Navegar_DejaPintarLaSeleccionAntesDeConstruirElDestino() => HeadlessAvalonia.Ejecutar(() =>
    {
        var sidebar = new SidebarViewModel("Prueba", "Administrador", _ => true);
        var orden = new List<string>();
        sidebar.ItemSelected += ruta => orden.Add(ruta);

        sidebar.NavigateCommand.Execute(Rutas.Socios);
        Assert.Empty(orden);
        Assert.True(sidebar.FlatItems.OfType<SICAFIN.Desktop.Navigation.Models.NavigationItem>()
            .Single(i => i.RouteKey == Rutas.Socios).IsSelected);
        Dispatcher.UIThread.Post(() => orden.Add("pintar"), DispatcherPriority.Render);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(new[] { "pintar", Rutas.Socios }, orden);
    });

    [Fact]
    public void EntradaActiva_NoRepiteLaNavegacionNiPierdeElEstado() => HeadlessAvalonia.Ejecutar(() =>
    {
        var sidebar = new SidebarViewModel("Prueba", "Administrador", _ => true);
        var destinos = new List<string>();
        sidebar.ItemSelected += destinos.Add;

        sidebar.NavigateCommand.Execute(Rutas.Socios);
        Dispatcher.UIThread.RunJobs();
        sidebar.NavigateCommand.Execute(Rutas.Socios);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(new[] { Rutas.Socios }, destinos);
    });

    [Fact]
    public void ClicsRapidos_SoloConstruyenLaUltimaPantalla() => HeadlessAvalonia.Ejecutar(() =>
    {
        var sidebar = new SidebarViewModel("Prueba", "Administrador", _ => true);
        var destinos = new List<string>();
        sidebar.ItemSelected += destinos.Add;

        sidebar.NavigateCommand.Execute(Rutas.Socios);
        sidebar.NavigateCommand.Execute(Rutas.Creditos);
        sidebar.NavigateCommand.Execute(Rutas.Ahorros);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(new[] { Rutas.Ahorros }, destinos);
    });

    [Fact]
    public void NavegacionExterna_NoEsReemplazadaPorUnClicAnterior() => HeadlessAvalonia.Ejecutar(() =>
    {
        var sidebar = new SidebarViewModel("Prueba", "Administrador", _ => true);
        var destinos = new List<string>();
        sidebar.ItemSelected += destinos.Add;

        sidebar.NavigateCommand.Execute(Rutas.Socios);
        sidebar.SelectItem(Rutas.Creditos);
        Dispatcher.UIThread.RunJobs();

        Assert.Empty(destinos);
    });

    [Fact]
    public void CerrarSesion_CancelaLaNavegacionPendiente() => HeadlessAvalonia.Ejecutar(() =>
    {
        var sidebar = new SidebarViewModel("Prueba", "Administrador", _ => true);
        var destinos = new List<string>();
        sidebar.ItemSelected += destinos.Add;

        sidebar.NavigateCommand.Execute(Rutas.Socios);
        sidebar.LogoutCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.Empty(destinos);
    });
}
