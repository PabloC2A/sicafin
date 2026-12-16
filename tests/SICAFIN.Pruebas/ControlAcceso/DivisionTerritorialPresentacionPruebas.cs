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
                var etiquetas = selectores
                    .Select(selector => Assert.IsType<TextBlock>(AutomationProperties.GetLabeledBy(selector)).Text)
                    .ToArray();
                Assert.Contains("Tipo de registro *", etiquetas);
                Assert.Contains("Provincia *", etiquetas);
                Assert.Contains("Cantón *", etiquetas);
                Assert.Contains("Tipo de parroquia *", etiquetas);
            },
            ancho: 850,
            alto: 640);
}
