using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.ControlAcceso;

[Trait("Categoria", "Escritorio")]
public sealed class DivisionTerritorialPresentacionPruebas
{
    [Fact]
    public Task FormularioVinculaLosSelectoresConSusEtiquetasVisibles() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaDivisionTerritorialViewModel(canal)
                {
                    TipoElemento = "PARROQUIA",
                };
                modelo.TipoParroquia = modelo.TiposParroquia[0];
                return (modelo, new PanelDivisionTerritorial { DataContext = new FormularioDivisionTerritorial(modelo) });
            },
            panel =>
            {
                var selectores = panel.GetVisualDescendants().OfType<ComboBox>().ToArray();
                var tipo = Assert.Single(selectores, selector => Equals(selector.SelectedItem, "PARROQUIA"));
                var parroquia = Assert.Single(selectores, selector => !ReferenceEquals(selector, tipo));
                Assert.Equal("Tipo de registro *", Assert.IsType<TextBlock>(AutomationProperties.GetLabeledBy(tipo)).Text);
                Assert.Equal("Tipo de parroquia *", Assert.IsType<TextBlock>(AutomationProperties.GetLabeledBy(parroquia)).Text);
            },
            ancho: 850,
            alto: 640);
}
