using Avalonia.Controls;
using Avalonia.Threading;
using MediatR;
using NSubstitute;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Configuracion.Productos;
using SICAFIN.Desktop.Views.Configuracion.Productos;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class EditoresProductoViewTests
{
    [Theory]
    [InlineData(ModoDialogoProducto.Credito)]
    [InlineData(ModoDialogoProducto.Ahorro)]
    [InlineData(ModoDialogoProducto.Aporte)]
    public void CampoNombre_UsaElEditorCorrespondiente_ConBindingBidireccional(ModoDialogoProducto modo)
    {
        HeadlessAvalonia.Ejecutar(() =>
        {
            var mediador = Substitute.For<IMediator>();
            using var navigation = new NavigationStore();
            var sesion = new SesionActual();
            UserControl vista;
            Func<string> nombre;
            switch (modo)
            {
                case ModoDialogoProducto.Credito:
                    var credito = new EditorProductoCreditoViewModel(mediador, sesion, navigation, _ => Task.CompletedTask);
                    vista = new EditorProductoCreditoView { DataContext = credito };
                    credito.NuevoCreditoNombre = "Inicial";
                    nombre = () => credito.NuevoCreditoNombre;
                    break;
                case ModoDialogoProducto.Ahorro:
                    var ahorro = new EditorProductoAhorroViewModel(mediador, sesion, navigation, _ => Task.CompletedTask);
                    vista = new EditorProductoAhorroView { DataContext = ahorro };
                    ahorro.NuevoAhorroNombre = "Inicial";
                    nombre = () => ahorro.NuevoAhorroNombre;
                    break;
                default:
                    var aporte = new EditorProductoAporteViewModel(mediador, sesion, navigation, _ => Task.CompletedTask);
                    vista = new EditorProductoAporteView { DataContext = aporte };
                    aporte.NuevoAporteNombre = "Inicial";
                    nombre = () => aporte.NuevoAporteNombre;
                    break;
            }

            var ventana = new Window { Content = vista };
            ventana.Show();
            try
            {
                Dispatcher.UIThread.RunJobs();
                var campo = vista.FindControl<TextBox>("campoNombre" + modo)!;
                Assert.Equal("Inicial", campo.Text);
                campo.SetCurrentValue(TextBox.TextProperty, "Editado desde el formulario");
                Dispatcher.UIThread.RunJobs();
                Assert.Equal("Editado desde el formulario", nombre());
            }
            finally
            {
                ventana.Close();
            }
        });
    }
}
