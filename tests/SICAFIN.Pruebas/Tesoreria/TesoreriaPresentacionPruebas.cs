using System.Net.Http;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Tesoreria;

[Trait("Categoria", "Escritorio")]
public sealed class TesoreriaPresentacionPruebas
{
    [Fact]
    public Task MovimientosBancariosMantieneVisiblesLasEtiquetasAlCapturar() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var transporte = new HttpClientHandler();
            using var canal = new CanalServicio(transporte);
            using var modelo = new PantallaConciliacionBancariaViewModel(canal);
            modelo.ValorMovimientoTexto = "10.25";
            modelo.ReferenciaMovimiento = "REF-1";
            var vista = new PantallaConciliacionBancaria { DataContext = modelo };

            EnVentana(vista, () =>
            {
                VerificarEtiqueta<ComboBox>(vista, "Tipo de movimiento");
                VerificarEtiqueta<TextBox>(vista, "Valor (USD)");
                VerificarEtiqueta<TextBox>(vista, "Referencia bancaria");
                VerificarEtiqueta<TextBox>(vista, "UUID de la transacción (opcional)");
            });

            return Task.CompletedTask;
        });

    [Fact]
    public Task OrdenesDeTesoreriaDistingueLasEtiquetasDeConceptoEnAmbasPestanas() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var transporte = new HttpClientHandler();
            using var canal = new CanalServicio(transporte);
            using var modelo = new PantallaOrdenesTesoreriaViewModel(canal);
            modelo.ConceptoPago = "Pago de prueba";
            modelo.ConceptoIngreso = "Ingreso de prueba";
            var vista = new PantallaOrdenesTesoreria { DataContext = modelo };

            EnVentana(vista, () =>
            {
                VerificarEtiqueta<TextBox>(vista, "Concepto del pago");

                var pestanas = Assert.Single(vista.GetVisualDescendants().OfType<TabControl>());
                pestanas.SelectedIndex = 1;
                Dispatcher.UIThread.RunJobs();

                VerificarEtiqueta<TextBox>(vista, "Concepto del ingreso");
            });

            return Task.CompletedTask;
        });

    private static void EnVentana(UserControl vista, Action verificar)
    {
        var ventana = new Window { Content = vista, Width = 1200, Height = 760 };
        try
        {
            ventana.Show();
            Dispatcher.UIThread.RunJobs();

            verificar();
        }
        finally
        {
            ventana.Close();
        }
    }

    private static void VerificarEtiqueta<TCampo>(UserControl vista, string texto)
        where TCampo : Control
    {
        var etiqueta = Assert.Single(vista.GetVisualDescendants().OfType<TextBlock>(),
            control => control.IsVisible && control.Text == texto);
        Assert.Single(vista.GetVisualDescendants().OfType<TCampo>(),
            campo => ReferenceEquals(etiqueta, AutomationProperties.GetLabeledBy(campo)));
    }
}
