using System.Net.Http;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.PrevencionLavado;

[Trait("Categoria", "Escritorio")]
public sealed class AuditoriaCumplimientoPresentacionPruebas
{
    [Fact]
    public Task AuditoriaIdentificaLosSelectoresDeAuditorAperturaYHallazgo() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var transporte = new HttpClientHandler();
            using var canal = new CanalServicio(transporte);
            using var modelo = new PantallaAuditoriasYHallazgosViewModel(canal);
            var vista = new PantallaAuditoriasYHallazgos { DataContext = modelo };

            EnVentana(vista, () =>
            {
                var pestanas = Assert.Single(vista.GetVisualDescendants().OfType<TabControl>());
                pestanas.SelectedIndex = 1;
                Dispatcher.UIThread.RunJobs();
                VerificarEtiqueta(vista, "Tipo de auditor *");
                VerificarEtiqueta(vista, "Tipo de auditoría *");

                pestanas.SelectedIndex = 2;
                Dispatcher.UIThread.RunJobs();
                VerificarEtiqueta(vista, "Nivel de riesgo *");
            });
            return Task.CompletedTask;
        });

    [Fact]
    public Task CumplimientoIdentificaLosFiltrosDeRosYResu() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var transporte = new HttpClientHandler();
            using var canal = new CanalServicio(transporte);
            using var modeloRos = new PantallaReportesRosViewModel(canal);
            using var modeloResu = new PantallaReportesResuViewModel(canal);
            var ros = new PantallaReportesRos { DataContext = modeloRos };
            var resu = new PantallaReportesResu { DataContext = modeloResu };

            EnVentana(ros, () => VerificarEtiqueta(ros, "Estado de envío"));
            EnVentana(resu, () => VerificarEtiqueta(resu, "Estado de la emisión"));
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

    private static void VerificarEtiqueta(UserControl vista, string texto)
    {
        var etiqueta = Assert.Single(vista.GetVisualDescendants().OfType<TextBlock>(),
            control => control.IsEffectivelyVisible && control.Text == texto);
        Assert.Single(vista.GetVisualDescendants().OfType<ComboBox>(),
            selector => ReferenceEquals(etiqueta, AutomationProperties.GetLabeledBy(selector)));
    }
}
