using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Tesoreria;

[Trait("Categoria", "Escritorio")]
public sealed class TesoreriaPresentacionPruebas
{
    [Fact]
    public Task MovimientosBancariosMantieneVisiblesLasEtiquetasAlCapturar() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaConciliacionBancariaViewModel(canal)
                {
                    ValorMovimientoTexto = "10.25",
                    ReferenciaMovimiento = "REF-1",
                };
                return (modelo, new PantallaConciliacionBancaria { DataContext = modelo });
            },
            vista =>
            {
                AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<ComboBox>(vista, "Tipo de movimiento");
                AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<TextBox>(vista, "Valor (USD)");
                AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<TextBox>(vista, "Referencia bancaria");
                AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<TextBox>(vista, "Identificador de la transacción (opcional)");
            });

    [Fact]
    public Task OrdenesDeTesoreriaDistingueLasEtiquetasDeConceptoEnAmbasPestanas() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaOrdenesTesoreriaViewModel(canal)
                {
                    ConceptoPago = "Pago de prueba",
                    ConceptoIngreso = "Ingreso de prueba",
                };
                return (modelo, new PantallaOrdenesTesoreria { DataContext = modelo });
            },
            vista =>
            {
                AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<TextBox>(vista, "Concepto del pago");

                var pestanas = Assert.Single(vista.GetVisualDescendants().OfType<TabControl>());
                pestanas.SelectedIndex = 1;
                Dispatcher.UIThread.RunJobs();

                AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<TextBox>(vista, "Concepto del ingreso");
            });
}
