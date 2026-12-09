using System.Net.Http;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Pruebas.Comun;

/// <summary>
/// Asistente compartido para pruebas de presentación y accesibilidad en Avalonia Headless.
/// Evita duplicar la creación de ventanas, drenaje del dispatcher y verificación de etiquetas visibles.
/// </summary>
internal static class AsistentePresentacionAvalonia
{
    internal static Task EnVentanaAsync<TVista>(
        Func<CanalServicio, (IDisposable Modelo, TVista Vista)> construir,
        Action<TVista> verificar,
        double ancho = 1200,
        double alto = 760)
        where TVista : Control =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var transporte = new HttpClientHandler();
            using var canal = new CanalServicio(transporte);
            var (modelo, vista) = construir(canal);
            using (modelo)
            {
                EnVentana(vista, () => verificar(vista), ancho, alto);
            }

            return Task.CompletedTask;
        });

    internal static void EnVentana(Control vista, Action verificar, double ancho = 1200, double alto = 760)
    {
        var ventana = new Window { Content = vista, Width = ancho, Height = alto };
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

    internal static void VerificarEtiquetaVinculada<TCampo>(Control vista, string textoEtiqueta)
        where TCampo : Control
    {
        var etiqueta = Assert.Single(
            vista.GetVisualDescendants().OfType<TextBlock>(),
            control => control.IsEffectivelyVisible && control.Text == textoEtiqueta);
        Assert.Single(
            vista.GetVisualDescendants().OfType<TCampo>(),
            campo => ReferenceEquals(etiqueta, AutomationProperties.GetLabeledBy(campo)));
    }

    internal static void VerificarEtiquetasVinculadas(Control vista, params string[] esperadas)
    {
        var etiquetadas = vista.GetVisualDescendants()
            .OfType<Control>()
            .Where(control => control is TextBox or ComboBox)
            .Select(control => AutomationProperties.GetLabeledBy(control))
            .OfType<TextBlock>()
            .Where(etiqueta => etiqueta.IsEffectivelyVisible)
            .Select(etiqueta => etiqueta.Text)
            .ToArray();

        Assert.All(esperadas, esperada => Assert.Contains(esperada, etiquetadas));
    }
}
