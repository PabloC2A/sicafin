using System.Net.Http;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.ControlAcceso;

[Trait("Categoria", "Escritorio")]
public sealed class DivisionTerritorialPresentacionPruebas
{
    [Fact]
    public Task FormularioVinculaLosSelectoresConSusEtiquetasVisibles() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var transporte = new HttpClientHandler();
            using var canal = new CanalServicio(transporte);
            using var modelo = new PantallaDivisionTerritorialViewModel(canal);
            modelo.TipoElemento = "PARROQUIA";
            modelo.TipoParroquia = modelo.TiposParroquia[0];
            var panel = new PanelDivisionTerritorial { DataContext = new FormularioDivisionTerritorial(modelo) };
            var ventana = new Window { Content = panel, Width = 850, Height = 640 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var selectores = panel.GetVisualDescendants().OfType<ComboBox>().ToArray();
                var tipo = Assert.Single(selectores, selector => Equals(selector.SelectedItem, "PARROQUIA"));
                var parroquia = Assert.Single(selectores, selector => ReferenceEquals(selector.SelectedItem, modelo.TipoParroquia));
                Assert.Equal("Tipo de registro *", Assert.IsType<TextBlock>(AutomationProperties.GetLabeledBy(tipo)).Text);
                Assert.Equal("Tipo de parroquia *", Assert.IsType<TextBlock>(AutomationProperties.GetLabeledBy(parroquia)).Text);
            }
            finally
            {
                ventana.Close();
            }

            return Task.CompletedTask;
        });
}
