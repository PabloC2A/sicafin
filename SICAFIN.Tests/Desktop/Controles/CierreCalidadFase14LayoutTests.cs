using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MediatR;
using NSubstitute;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Controls.Forms;
using SICAFIN.Desktop.Views.Creditos.Cartera;
using SICAFIN.Tests.Desktop.ViewModels;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class CierreCalidadFase14LayoutTests
{
    [Theory]
    [InlineData(720, false)] [InlineData(1280, false)]
    [InlineData(720, true)] [InlineData(1280, true)]
    public Task FormulariosCartera_EstiloCompartidoConservaAlturas_YNoAfectaEditorNumericoInterno(int ancho, bool oscuro)
        => HeadlessAvalonia.EjecutarAsync(async () =>
        {
            var m = Substitute.For<IMediator>(); using var nav = new NavigationStore();
            var vm = CreditoFase7Datos.Cartera(m, nav); await vm.CargaActual;
            vm.Credito = CreditoFase7Datos.Credito("Activo");
            Control[] vistas =
            [
                new BuroCarteraView { DataContext = vm.GestionCredito },
                new CargosCarteraView { DataContext = vm.GestionCredito },
                new OficialesCarteraView { DataContext = vm.GestionCredito },
                new PausasCarteraView { DataContext = vm.GestionCredito },
                new TraspasosCarteraView { DataContext = vm.GestionCredito },
                new GarantesCarteraView { DataContext = vm.Garantes },
                new ReestructuraCarteraView { DataContext = vm.Reestructura }
            ];
            foreach (var vista in vistas)
            {
                var ventana = new Window { Width = ancho, Height = 1000, RequestedThemeVariant = oscuro ? ThemeVariant.Dark : ThemeVariant.Light, Content = new ScrollViewer { Content = vista } };
                try
                {
                    ventana.Show(); Dispatcher.UIThread.RunJobs(); ventana.UpdateLayout();
                    var campos = vista.GetVisualDescendants().OfType<Control>().Where(c => c is ComboBox or NumericUpDown or CalendarDatePicker || c is TextBox && !c.Classes.Contains("numeric-editor")).ToArray();
                    Assert.NotEmpty(campos);
                    foreach (var campo in campos)
                    {
                        Assert.Equal(48d, campo.Height);
                        // AmountInput conserva el mínimo de su token local (42); su altura efectiva es 48.
                        var montoInterno = campo.Name == "NumeroInterno" && campo.GetVisualAncestors().OfType<AmountInput>().Any();
                        Assert.Equal(montoInterno ? 42d : 48d, campo.MinHeight);
                        if (campo is TextBox texto) Assert.Equal(Avalonia.Layout.VerticalAlignment.Center, texto.VerticalContentAlignment);
                    }
                    foreach (var boton in vista.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Any(clase => clase is "primary-button" or "secondary-button" or "caution-button" or "danger-button")))
                    {
                        Assert.Equal(48d, boton.Height);
                        Assert.Equal(48d, boton.MinHeight);
                    }
                    foreach (var editor in vista.GetVisualDescendants().OfType<TextBox>().Where(t => t.Classes.Contains("numeric-editor")))
                        Assert.NotEqual(48d, editor.Height);
                }
                finally { ventana.Close(); }
            }
            vm.Desactivar();
        });
}
