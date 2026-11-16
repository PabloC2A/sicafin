using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MediatR;
using NSubstitute;
using SICAFIN.Desktop.Controls;
using SICAFIN.Desktop.Controls.Forms;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Desktop.Views.Seguridad;
using SICAFIN.Tests.Desktop.ViewModels;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class SeguridadCalidadFase4LayoutTests
{
    [Theory]
    [InlineData(520, false)]
    [InlineData(900, false)]
    [InlineData(520, true)]
    [InlineData(900, true)]
    public void Registro_SeAdaptaYSuClaveSeRetiraDelControlAlCerrar(int ancho, bool oscuro)
        => HeadlessAvalonia.Ejecutar(() =>
    {
        var m = Substitute.For<IMediator>(); SeguridadFase4Datos.Preparar(m, SeguridadFase4Datos.Usuario(), SeguridadFase4Datos.Rol());
        using var nav = new NavigationStore(); var padre = new UsuariosViewModel(m, SeguridadFase4Datos.Sesion(), nav);
        nav.CurrentViewModel = padre; padre.AlternarFormularioCommand.Execute(null);
        var dialogo = Assert.IsType<UsuarioRegistroViewModel>(nav.CurrentModalViewModel);
        padre.Clave = "SoloCapturaUi1!";
        var view = new UsuarioRegistroView { DataContext = dialogo };
        var window = new Window { Width = ancho, Height = 800,
            RequestedThemeVariant = oscuro ? ThemeVariant.Dark : ThemeVariant.Light, Content = new ScrollViewer { Content = view } };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var codigo = view.FindControl<TextBox>("campoCodigo")!;
            var nombres = view.FindControl<TextBox>("campoNombres")!;
            var clave = view.FindControl<PasswordField>("campoClave")!;
            var origen = codigo.TranslatePoint(default, view)!.Value;
            var destino = nombres.TranslatePoint(default, view)!.Value;
            if (ancho < 600) Assert.True(destino.Y > origen.Y);
            else Assert.InRange(Math.Abs(destino.Y - origen.Y), 0, 1);
            foreach (var input in new Control[] { codigo, nombres, clave, view.FindControl<ComboBox>("campoRol")! })
            {
                var punto = input.TranslatePoint(default, view)!.Value;
                Assert.InRange(punto.X + input.Bounds.Width, 1, window.ClientSize.Width + 1);
            }
            Assert.False(clave.IsRevealed);
            nav.CloseModal(); Dispatcher.UIThread.RunJobs();
            Assert.Empty(padre.Clave);
            Assert.Empty(clave.Text);
        }
        finally { window.Close(); }
    });

    [Theory]
    [InlineData(720, false)]
    [InlineData(1280, false)]
    [InlineData(720, true)]
    [InlineData(1280, true)]
    public void Usuarios_ColumnasAlineadasYOcultaAccionesAlPerderPermiso(int ancho, bool oscuro)
        => HeadlessAvalonia.Ejecutar(() =>
    {
        var m = Substitute.For<IMediator>(); SeguridadFase4Datos.Preparar(m, SeguridadFase4Datos.Usuario(), SeguridadFase4Datos.Rol());
        using var nav = new NavigationStore(); var sesion = SeguridadFase4Datos.Sesion();
        var vm = new UsuariosViewModel(m, sesion, nav); nav.CurrentViewModel = vm;
        var view = new UsuariosView { DataContext = vm };
        var window = new Window { Width = ancho, Height = 900,
            RequestedThemeVariant = oscuro ? ThemeVariant.Dark : ThemeVariant.Light, Content = new ScrollViewer { Content = view } };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var table = view.FindControl<StandardTable>("GuideTable")!;
            var header = Assert.IsType<Grid>(table.Header);
            var rows = Assert.IsType<ListBox>(table.Rows);
            var row = Assert.Single(rows.GetVisualDescendants().OfType<Grid>(), grid => grid.ColumnDefinitions.Count == 5);
            for (var i = 0; i < 5; i++) Assert.InRange(Math.Abs(header.ColumnDefinitions[i].ActualWidth - row.ColumnDefinitions[i].ActualWidth), 0, 1);
            var nuevo = Assert.Single(view.GetVisualDescendants().OfType<Button>(), button => ReferenceEquals(button.Command, vm.AlternarFormularioCommand));
            Assert.True(nuevo.IsEffectivelyVisible);
            sesion.Iniciar(sesion.Sesion! with { Permisos = [] }); Dispatcher.UIThread.RunJobs();
            Assert.False(nuevo.IsEffectivelyVisible);
            Assert.Empty(vm.Usuarios);
            Assert.False(table.IsVisible);
            Assert.InRange(view.Bounds.Width, 1, window.ClientSize.Width + 1);
        }
        finally { window.Close(); }
    });
}
