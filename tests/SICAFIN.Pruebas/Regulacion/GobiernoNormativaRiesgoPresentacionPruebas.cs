using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Controles.Formularios;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Regulacion;

[Trait("Categoria", "Escritorio")]
public sealed class GobiernoNormativaRiesgoPresentacionPruebas
{
    [Fact]
    public Task ResolucionIdentificaElSelectorDeSesionRegistrada() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaAdoptarResolucionViewModel(canal);
                return (modelo, new PanelAdoptarResolucion { DataContext = new FormularioAdoptarResolucion(modelo) });
            },
            vista =>
            {
                var selector = Assert.IsType<ComboBox>(vista.FindControl<ComboBox>("SelectorSesionesRegistradas"));
                var etiqueta = Assert.IsType<TextBlock>(AutomationProperties.GetLabeledBy(selector));
                Assert.Equal("Sesión registrada", etiqueta.Text);
                Assert.True(etiqueta.IsEffectivelyVisible);
            });

    [Fact]
    public Task ManualConFechaIngresadaConservaLaEtiquetaYElNombreAccesible() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaManualCreditoViewModel(canal)
                {
                    FechaReferencia = "2026-12-01",
                };
                return (modelo, new PantallaManualCredito { DataContext = modelo });
            },
            vista =>
            {
                var fecha = Assert.Single(vista.GetVisualDescendants().OfType<CampoBusqueda>());
                var entrada = Assert.IsType<TextBox>(fecha.FindControl<TextBox>("EntradaBusqueda"));
                Assert.Equal("01/12/2026", entrada.Text);
                var etiqueta = Assert.Single(
                    vista.GetVisualDescendants().OfType<TextBlock>(),
                    texto => texto.IsEffectivelyVisible
                        && texto.Classes.Contains("etiqueta-campo")
                        && texto.Text == "Fecha de referencia (DD/MM/AAAA, opcional)");
                Assert.Equal(etiqueta.Text, AutomationProperties.GetName(entrada));
            });

    [Fact]
    public Task CastigoExplicaLosDatosNecesariosSinMostrarElCodigoInterno() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaCastigoCreditoViewModel(canal);
                return (modelo, new PantallaCastigoCredito { DataContext = modelo });
            },
            vista =>
            {
                var textos = vista.GetVisualDescendants()
                    .OfType<TextBlock>()
                    .Where(texto => texto.IsEffectivelyVisible)
                    .ToArray();
                Assert.Contains(textos, texto => texto.Text == "Crédito seleccionado");
                Assert.Contains(textos, texto => texto.Text == "Resolución aprobada *");
                Assert.Contains(textos, texto => texto.Text == "Doble firma y respaldo");
                Assert.Contains(textos, texto => texto.Text == "Castigo por incobrabilidad declarada");
                Assert.DoesNotContain(textos, texto => texto.Text?.Contains("D7 aún no expone", StringComparison.Ordinal) == true);
            });
}
