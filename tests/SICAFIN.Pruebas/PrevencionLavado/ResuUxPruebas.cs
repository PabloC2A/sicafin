using System.Net.Http;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.PrevencionLavado;

public sealed class ResuUxPruebas
{
    [Theory]
    [InlineData(620)]
    [InlineData(1080)]
    [InlineData(1560)]
    public Task PantallaPobladaConservaIndicadoresYTabla(int ancho) => SesionAvalonia.EjecutarAsync(() =>
    {
        using var canal = new CanalServicio(new HttpClientHandler());
        using var modelo = new PantallaReportesResuViewModel(canal);
        modelo.TablaResu.Cargar([new FilaTexto("Emisión v1", "17/12/2026", "v1", "12", "Generado", "emision-interna")]);
        var vista = new PantallaReportesResu { DataContext = modelo };
        var ventana = new Window { Content = vista, Width = ancho, Height = 760 };
        try
        {
            ventana.Show();
            Dispatcher.UIThread.RunJobs();
            Assert.Contains(vista.GetVisualDescendants().OfType<TextBlock>(), texto => texto.Text == "Resumen de emisiones");
            Assert.Contains(vista.GetVisualDescendants().OfType<ListBox>(), lista => lista.Items.Count == 1);
            Assert.DoesNotContain(vista.GetVisualDescendants().OfType<TextBlock>(), texto => texto.Text == "emision-interna");
        }
        finally
        {
            ventana.Close();
        }

        return Task.CompletedTask;
    });
}
