using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Reporting;
using SICAFIN.Desktop.Controls.Layout;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Navigation;
using SICAFIN.Desktop.ViewModels.Reportes;
using SICAFIN.Desktop.Views.Navigation;
using SICAFIN.Desktop.Views.Reportes;
using SICAFIN.Tests.Desktop.ViewModels;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class InicioShellCalidadFase12LayoutTests
{
    [Theory]
    [InlineData(720, false)] [InlineData(1280, false)]
    [InlineData(720, true)] [InlineData(1280, true)]
    public void PortadasYReportes_UsanEncabezadoComunYAccionesSinDesbordar(int ancho, bool oscuro)
        => HeadlessAvalonia.Ejecutar(() =>
    {
        using var nav = new NavigationStore(); var socios = new SociosLandingViewModel(nav);
        Verificar(new SociosLandingView { DataContext = socios }, vista =>
        {
            var encabezado = Assert.Single(vista.GetVisualDescendants().OfType<PageHeader>());
            Assert.Equal("Socios", encabezado.Title); Assert.Equal("Inicio › Socios", encabezado.Breadcrumb); Assert.False(encabezado.ShowPrimaryAction);
        });
        var vm = new ReportesViewModel(Substitute.For<IMediator>(), Substitute.For<IServicioReportes>(), nav, FechaFija.Defecto, ReportesViewModelTests.SesionConReportes());
        Verificar(new ReportesView { DataContext = vm }, vista =>
        {
            var comandos = new System.Windows.Input.ICommand[] { vm.GenerarLibroPdfCommand, vm.GenerarLibroExcelCommand, vm.GenerarBalancePdfCommand, vm.GenerarBalanceExcelCommand, vm.GenerarCarteraPdfCommand };
            var botones = vista.GetVisualDescendants().OfType<Button>().Where(b => comandos.Contains(b.Command)).ToArray();
            Assert.Equal(5, botones.Length); Assert.All(botones, b => Assert.True(b.Bounds.Height >= 42));
        });

        void Verificar(Control vista, Action<Control> comprobar)
        {
            var ventana = new Window { Width = ancho, Height = 1100, RequestedThemeVariant = oscuro ? ThemeVariant.Dark : ThemeVariant.Light, Content = new ScrollViewer { Content = vista } };
            try { ventana.Show(); Dispatcher.UIThread.RunJobs(); ventana.UpdateLayout(); comprobar(vista); Assert.InRange(vista.Bounds.Width, 1, ventana.ClientSize.Width + 1); }
            finally { ventana.Close(); }
        }
    });
}
