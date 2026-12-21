using System.Net.Http;
using System.Security.Cryptography;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Google.Protobuf;
using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Reportes;

public sealed class ReportesContablesUxPruebas
{
    [Theory]
    [InlineData(620)]
    [InlineData(1080)]
    [InlineData(1560)]
    public Task VistaPreviaPobladaMantieneAnchosCompartidos(int ancho) => SesionAvalonia.EjecutarAsync(() =>
    {
        using var canal = new CanalServicio(new HttpClientHandler());
        var modelo = new VistaPreviaReporteViewModel(canal, new ConsultaReporteContableSolicitud(), _ => Task.FromResult<string?>(null));
        var celdas = new CeldaVisualReporte[] { new("00012", 160), new("001.200", 290) };
        modelo.Filas.Add(new FilaVistaReporte(["00012", "001.200"]) { CeldasVisuales = celdas });
        var vista = new VistaPreviaReporte { DataContext = modelo };
        var ventana = new Window { Content = vista, Width = ancho, Height = 760 };
        try
        {
            ventana.Show();
            Dispatcher.UIThread.RunJobs();
            var tabla = Assert.Single(vista.GetVisualDescendants().OfType<ListBox>());
            Assert.Single(tabla.Items);
            Assert.Contains(tabla.GetVisualDescendants().OfType<TextBlock>(),
                texto => texto.Text == "001.200" && texto.Width == 290);
        }
        finally
        {
            ventana.Close();
        }

        return Task.CompletedTask;
    });

    [Theory]
    [InlineData("pdf")]
    [InlineData("excel")]
    [InlineData("imprimir")]
    public Task CambioDeFiltroInvalidaLaOperacionMientrasSeEligeDestino(string operacion) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteSinExportacion();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-reporte");
            using var modelo = new PantallaReportesContablesViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            var iniciado = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var selector = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
            modelo.ConectarSelectorRuta(_ =>
            {
                iniciado.TrySetResult();
                return selector.Task;
            });
            var comando = operacion switch
            {
                "pdf" => modelo.ExportarVistaPreviaPdfCommand,
                "excel" => modelo.ExportarVistaPreviaExcelCommand,
                _ => modelo.ImprimirVistaPreviaCommand,
            };

            var ejecucion = comando.ExecuteAsync(null);
            var destino = Path.Join(Path.GetTempPath(), Guid.CreateVersion7().ToString("N") + ".pdf");
            try
            {
                await iniciado.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
                Assert.True(modelo.Ocupado);
                modelo.FechaCorteVistaPrevia = "15/12/2026";
                Assert.True(modelo.Ocupado);
                selector.SetResult(destino);
            }
            finally
            {
                selector.TrySetResult(null);
            }
            await ejecucion.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

            Assert.Equal(0, transporte.Llamadas);
            Assert.False(File.Exists(destino));
            Assert.False(modelo.TieneArchivoVistaPrevia);
            Assert.False(modelo.Ocupado);
            modelo.AbrirVistaPreviaCommand.Execute(null);
            Assert.Contains("Primero exporte", modelo.Mensaje, StringComparison.Ordinal);
        });

    [Fact]
    public Task CambioDeFiltroDesvinculaElArchivoYaExportado() => SesionAvalonia.EjecutarAsync(async () =>
    {
        using var transporte = new TransporteExportacionValida();
        using var canal = new CanalServicio(transporte);
        canal.EstablecerSesion("sesion-reporte");
        using var modelo = new PantallaReportesContablesViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        var destino = Path.Join(Path.GetTempPath(), Guid.CreateVersion7().ToString("N") + ".pdf");
        modelo.ConectarSelectorRuta(_ => Task.FromResult<string?>(destino));

        try
        {
            await modelo.ExportarVistaPreviaPdfCommand.ExecuteAsync(null);
            Assert.True(modelo.TieneArchivoVistaPrevia, modelo.Mensaje);
            Assert.True(File.Exists(destino));
            Assert.False(modelo.Ocupado);

            modelo.FechaCorteVistaPrevia = "15/12/2026";
            Assert.False(modelo.TieneArchivoVistaPrevia);
            Assert.False(modelo.Ocupado);
            modelo.AbrirVistaPreviaCommand.Execute(null);

            Assert.Contains("Primero exporte", modelo.Mensaje, StringComparison.Ordinal);
            Assert.True(File.Exists(destino));
        }
        finally
        {
            File.Delete(destino);
        }
    });

    private sealed class TransporteExportacionValida : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.EndsWith("/ExportarReporte", request.RequestUri!.AbsolutePath, StringComparison.Ordinal);
            byte[] datos = [1, 2, 3];
            var fragmento = ContratosGrpcPrueba.Crear("Comun.FragmentoArchivoReporte",
                ("indice", 0), ("datos", ByteString.CopyFrom(datos)),
                ("huella_sha256", Convert.ToHexString(SHA256.HashData(datos)).ToLowerInvariant()),
                ("nombre_archivo", "reporte.pdf"), ("tipo_contenido", "application/pdf"), ("es_ultimo", true));
            return Task.FromResult(ContratosGrpcPrueba.Enmarcar(fragmento));
        }
    }

    private sealed class TransporteSinExportacion : HttpMessageHandler
    {
        public int Llamadas { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Llamadas++;
            throw new InvalidOperationException("La operación obsoleta no debe iniciar un RPC.");
        }
    }

    [Fact]
    public void ProyeccionUsaOrdenYAnchoDelEncabezadoSinInterpretarValores()
    {
        var (cabecera, filas) = TablaVisualReporte.Crear(
            [("cuenta", "Cuenta"), ("total", "Total acumulado de la operación")],
            [[("total", "001.200"), ("cuenta", "00012")]]);
        var fila = Assert.Single(filas);
        Assert.Equal(["00012", "001.200"], fila.Celdas.Select(c => c.Texto));
        Assert.Equal(cabecera.Select(c => c.Ancho), fila.Celdas.Select(c => c.Ancho));
    }
}
