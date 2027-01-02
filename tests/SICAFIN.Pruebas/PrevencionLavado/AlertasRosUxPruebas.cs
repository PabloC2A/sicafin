using System.Net.Http;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.PrevencionLavado;

public sealed class AlertasRosUxPruebas
{
    [Fact]
    public Task CambiarAlertaConConfirmacionAbiertaNoEnviaCierre() => SesionAvalonia.EjecutarAsync(async () =>
    {
        using var transporte = new TransporteSinEscritura();
        using var canal = new CanalServicio(transporte);
        canal.EstablecerSesion("sesion-prevencion");
        using var modelo = new PantallaAlertasLavadoViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        var id = Guid.CreateVersion7().ToString("D");
        modelo.AlertaLavadoId = id;
        modelo.Analisis = "Análisis inicial de la alerta";
        modelo.DecisionCierre = modelo.Decisiones[1];
        modelo.SolicitarCierreCommand.Execute(null);
        Assert.True(modelo.MostrarConfirmacion);
        Assert.DoesNotContain(id, modelo.ResumenConfirmacion, StringComparison.Ordinal);
        modelo.AlertaLavadoId = Guid.CreateVersion7().ToString("D");

        await modelo.ConfirmarOperacionCommand.ExecuteAsync(null);

        Assert.Equal(0, transporte.Llamadas);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task CambiarConstanciaConConfirmacionAbiertaNoEnviaEscritura(bool resu) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteSinEscritura();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-prevencion");
            var usuario = Guid.CreateVersion7();
            var id = Guid.CreateVersion7().ToString("D");
            using var ros = new PantallaReportesRosViewModel(canal);
            using var reporte = new PantallaReportesResuViewModel(canal);
            if (resu)
            {
                reporte.CambiarUsuario(usuario);
                var fila = new FilaTexto("Emisión v1", Id: id);
                reporte.TablaResu.Cargar([fila]);
                reporte.TablaResu.Seleccionada = fila;
                reporte.FechaEnvio = "2026-02-10";
                reporte.AcuseRecibo = "ACUSE-01";
                reporte.SolicitarEnvioResuCommand.Execute(null);
                Assert.True(reporte.MostrarConfirmacion);
                reporte.TablaResu.Seleccionada = null;
                await reporte.ConfirmarOperacionCommand.ExecuteAsync(null);
            }
            else
            {
                ros.CambiarUsuario(usuario);
                ros.RosId = id;
                ros.FechaEnvio = "2026-02-10";
                ros.NumeroUafe = "UAFE-01";
                ros.SolicitarEnvioRosCommand.Execute(null);
                Assert.True(ros.MostrarConfirmacion);
                ros.EnvioSesionComiteId = Guid.CreateVersion7().ToString("D");
                await ros.ConfirmarOperacionCommand.ExecuteAsync(null);
            }

            Assert.Equal(0, transporte.Llamadas);
        });

    private sealed class TransporteSinEscritura : HttpMessageHandler
    {
        public int Llamadas { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Llamadas++;
            throw new InvalidOperationException("No se debe enviar el cierre de la alerta anterior.");
        }
    }

    [Theory]
    [InlineData(620)]
    [InlineData(1080)]
    [InlineData(1560)]
    public Task ListadosPobladosMuestranReferenciasHumanas(int ancho) => SesionAvalonia.EjecutarAsync(() =>
    {
        using var canal = new CanalServicio(new HttpClientHandler());
        using var alertas = new PantallaAlertasLavadoViewModel(canal);
        using var ros = new PantallaReportesRosViewModel(canal);
        alertas.TablaAlertas.Cargar([new FilaTexto("Alerta A1B2C3D4…", "17/12/2026", "$ 1.250,00", "En revisión", "Seguimiento", "0f6a9de0-61cf-7b30-b437-e78fab68d0ac")]);
        ros.TablaRos.Cargar([new FilaTexto("ROS 1234ABCD…", "17/12/2026", "—", "—", "Pendiente", "1234abcd-61cf-7b30-b437-e78fab68d0ac")]);

        var alertasVista = new PantallaAlertasLavado { DataContext = alertas };
        var rosVista = new PantallaReportesRos { DataContext = ros };
        var ventana = new Window
        {
            Content = new StackPanel { Children = { alertasVista, rosVista } },
            Width = ancho,
            Height = 900,
        };
        try
        {
            ventana.Show();
            Dispatcher.UIThread.RunJobs();
            Assert.Contains(alertasVista.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "REFERENCIA");
            Assert.Contains(rosVista.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "REFERENCIA");
            Assert.Contains(alertasVista.GetVisualDescendants().OfType<TextBlock>(), t => t.Text?.Contains("Alerta A1B2C3D4…", StringComparison.Ordinal) == true);
            Assert.Contains(rosVista.GetVisualDescendants().OfType<TextBlock>(), t => t.Text?.Contains("ROS 1234ABCD…", StringComparison.Ordinal) == true);
            Assert.DoesNotContain(alertasVista.GetVisualDescendants().OfType<TextBlock>(), t => t.Text?.Contains("0f6a9de0-61cf-7b30-b437-e78fab68d0ac", StringComparison.Ordinal) == true);
            Assert.DoesNotContain(rosVista.GetVisualDescendants().OfType<TextBlock>(), t => t.Text?.Contains("1234abcd-61cf-7b30-b437-e78fab68d0ac", StringComparison.Ordinal) == true);
        }
        finally
        {
            ventana.Close();
        }

        return Task.CompletedTask;
    });
}
