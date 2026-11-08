using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MediatR;
using NSubstitute;
using SICAFIN.Desktop.Controls.Forms;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Desktop.Views.Seguridad;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class RegistroAdministracionLayoutTests
{
    [Fact]
    public void ModalUsuario_ConservaBindingsYAlturaDeClaveYRol()
        => HeadlessAvalonia.Ejecutar(() =>
    {
        using var nav = new NavigationStore();
        var padre = new UsuariosViewModel(Substitute.For<IMediator>(), new SesionActual(), nav);
        var vista = new UsuarioRegistroView { DataContext = new UsuarioRegistroViewModel(padre) };
        var ventana = new Window { Width = 780, Height = 650, Content = vista };
        try
        {
            ventana.Show(); Dispatcher.UIThread.RunJobs(); ventana.UpdateLayout();
            var codigo = vista.FindControl<TextBox>("campoCodigo")!;
            codigo.SetCurrentValue(TextBox.TextProperty, "prueba"); Dispatcher.UIThread.RunJobs();
            Assert.Equal("prueba", padre.Codigo);
            var clave = vista.FindControl<PasswordField>("campoClave")!;
            var rol = vista.FindControl<ComboBox>("campoRol")!;
            var editor = Assert.Single(clave.GetVisualDescendants().OfType<TextBox>());
            Assert.Equal(rol.Bounds.Height, editor.Bounds.Height, 1);
        }
        finally { ventana.Close(); }
    });
}
