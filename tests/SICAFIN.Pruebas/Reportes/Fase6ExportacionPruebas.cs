using System.Net.Http;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio.Controles.Exportacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Reportes;

public sealed class Fase6ExportacionPruebas
{
    [Fact]
    public Task LasTresSeccionesYLaVistaPreviaUsanBotonesDeExportacion() => SesionAvalonia.EjecutarAsync(() =>
    {
        using var canal = new CanalServicio(new HttpClientHandler());
        canal.EstablecerSesion("sesion-reporte");
        using var modelo = new PantallaReportesContablesViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        var pantalla = new PantallaReportesContables { DataContext = modelo };
        var ventana = new Window { Content = pantalla, Width = 1280, Height = 900 };
        try
        {
            ventana.Show();
            Dispatcher.UIThread.RunJobs();
            var tabs = Assert.Single(pantalla.GetVisualDescendants().OfType<TabControl>());
            var conteos = new List<int>();
            for (var indice = 0; indice < tabs.Items.Count; indice++)
            {
                tabs.SelectedIndex = indice;
                Dispatcher.UIThread.RunJobs();
                conteos.Add(pantalla.GetVisualDescendants().OfType<BotonExportacion>().Count());
            }

            Assert.Equal(3, conteos.Count);
            Assert.All(conteos, cantidad => Assert.Equal(2, cantidad));
            Assert.DoesNotContain(pantalla.GetVisualDescendants().OfType<Button>(), boton => boton is not BotonExportacion && boton.Content is string texto && texto.StartsWith("Exportar", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            ventana.Close();
        }

        return Task.CompletedTask;
    });

    [Fact]
    public Task LaVistaPreviaContieneDosBotonesDeExportacion() => SesionAvalonia.EjecutarAsync(() =>
    {
        using var canal = new CanalServicio(new HttpClientHandler());
        var modelo = new VistaPreviaReporteViewModel(canal, new ConsultaReporteContableSolicitud(), _ => Task.FromResult<string?>(null));
        var vista = new VistaPreviaReporte { DataContext = modelo };
        var ventana = new Window { Content = vista, Width = 900, Height = 700 };
        try
        {
            ventana.Show();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(2, vista.GetVisualDescendants().OfType<BotonExportacion>().Count());
            Assert.DoesNotContain(vista.GetVisualDescendants().OfType<Button>(), boton => boton is not BotonExportacion && boton.Content is string texto && texto.StartsWith("Descargar", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            ventana.Close();
        }

        return Task.CompletedTask;
    });
    [Fact]
    public async Task CancelarSeleccionDeDestinoNoConfirmaExportacion()
    {
        using var canal = new CanalServicio(new HttpClientHandler());
        var modelo = new VistaPreviaReporteViewModel(
            canal,
            new ConsultaReporteContableSolicitud(),
            _ => Task.FromResult<string?>(null));

        await modelo.DescargarPdfCommand.ExecuteAsync(null);

        Assert.Equal(string.Empty, modelo.ConfirmacionExportacion);
    }
}
