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
public sealed class PrivacidadPresentacionPruebas
{
    [Fact]
    public Task SolicitudDelTitularIdentificaElSelectorDeDerecho() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var transporte = new HttpClientHandler();
            using var canal = new CanalServicio(transporte);
            using var modelo = new PantallaDerechosTitularViewModel(canal);
            var dialogo = new DialogoRegistrarDerechoTitular { DataContext = new FormularioDerechoTitular(modelo) };
            VerificarEtiqueta(dialogo, "Derecho solicitado *");
            return Task.CompletedTask;
        });

    [Fact]
    public Task RegistroDeIncidenteIdentificaElSelectorDeTipo() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var transporte = new HttpClientHandler();
            using var canal = new CanalServicio(transporte);
            using var modelo = new PantallaIncidentesSeguridadViewModel(canal);
            var panel = new PanelRegistrarIncidente { DataContext = new FormularioRegistrarIncidente(modelo) };
            VerificarEtiqueta(panel, "Tipo de incidente *");
            return Task.CompletedTask;
        });

    private static void VerificarEtiqueta(UserControl vista, string texto)
    {
        var ventana = new Window { Content = vista, Width = 850, Height = 700 };
        try
        {
            ventana.Show();
            Dispatcher.UIThread.RunJobs();

            var selector = Assert.Single(vista.GetVisualDescendants().OfType<ComboBox>());
            var etiqueta = Assert.IsType<TextBlock>(AutomationProperties.GetLabeledBy(selector));
            Assert.Equal(texto, etiqueta.Text);
            Assert.True(etiqueta.IsEffectivelyVisible);
        }
        finally
        {
            ventana.Close();
        }
    }
}
