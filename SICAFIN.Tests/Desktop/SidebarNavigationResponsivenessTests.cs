using Avalonia.Threading;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.ViewModels;

namespace SICAFIN.Tests.Desktop;

public sealed class SidebarNavigationResponsivenessTests
{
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
