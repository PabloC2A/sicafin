using System.Net.Http;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Controles.Tablas;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Reportes;

[Trait("Categoria", "Escritorio")]
public sealed class EstructurasReporteUxPruebas
{
    [Theory]
    [InlineData(620)]
    [InlineData(1080)]
    [InlineData(1560)]
    public Task CatalogoPobladoEnTresAnchos(int ancho) => SesionAvalonia.EjecutarAsync(async () =>
    {
        using var transporte = new TransporteEstructuras();
        using var canal = new CanalServicio(transporte);
        canal.EstablecerSesion("sesion-estructuras");
        using var modelo = new PantallaEstructurasReporteViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        await modelo.ListarEstructurasCommand.ExecuteAsync(null);
        var fila = Assert.Single(modelo.PaginadorEstructuras.Elementos);
        Assert.Equal("1", modelo.TotalEstructuras);
        Assert.Equal("10", modelo.TotalCamposCatalogo);
        Assert.Equal("ZIP · XML y MD5", fila.FormatoVisible);
        var vista = new PantallaEstructurasReporte { DataContext = modelo };
        var ventana = new Window { Content = vista, Width = ancho, Height = 900 };
        try
        {
            ventana.Show();
            Dispatcher.UIThread.RunJobs();
            var tabla = Assert.Single(vista.GetVisualDescendants().OfType<TablaEstandar>(), t => t.IsEffectivelyVisible);
            Assert.Single(Assert.Single(tabla.GetVisualDescendants().OfType<ListBox>()).Items);
            Assert.True(tabla.Bounds.Width > 0 && tabla.Bounds.Width <= ancho);
            Assert.Equal(ancho == 620, tabla.AnchoContenido > tabla.Bounds.Width + 1);
        }
        finally { ventana.Close(); }
    });

    [Fact]
    public Task CambiarFiltroDesvinculaSeleccionYPreparacion() => SesionAvalonia.EjecutarAsync(async () =>
    {
        using var transporte = new TransporteEstructuras();
        using var canal = new CanalServicio(transporte);
        canal.EstablecerSesion("sesion-estructuras");
        using var modelo = new PantallaEstructurasReporteViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        await modelo.ListarEstructurasCommand.ExecuteAsync(null);
        modelo.EstructuraSeleccionada = Assert.Single(modelo.PaginadorEstructuras.Elementos);
        Assert.NotEmpty(modelo.RequiereEstructuraId);
        modelo.FiltroCodigo = "C02";
        Assert.Null(modelo.EstructuraSeleccionada);
        Assert.Empty(modelo.RequiereEstructuraId);
        Assert.Empty(modelo.CodigoEstructuraPreparar);
        Assert.True(modelo.PaginadorEstructuras.Vacio);
    });

    [Fact]
    public Task CambioDurantePreparacionNoPublicaArchivoObsoleto() => SesionAvalonia.EjecutarAsync(async () =>
    {
        using var transporte = new TransporteEstructuras { DemorarPreparacion = true };
        using var canal = new CanalServicio(transporte);
        canal.EstablecerSesion("sesion-estructuras");
        using var modelo = new PantallaEstructurasReporteViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        modelo.PeriodoPrepararId = Guid.CreateVersion7().ToString("D");
        modelo.CodigoEstructuraPreparar = "C01";
        var tarea = modelo.PrepararEstructuraCommand.ExecuteAsync(null);
        await transporte.Inicio.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        modelo.CodigoEstructuraPreparar = "C02";
        transporte.Responder.TrySetResult();
        await tarea.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.False(modelo.TieneArchivoGenerado);
        Assert.Empty(modelo.ResumenPreparacion);
        Assert.Empty(modelo.ReporteEnvioId);
    });

    private sealed class TransporteEstructuras : HttpMessageHandler
    {
        public bool DemorarPreparacion { get; init; }
        public TaskCompletionSource Inicio { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Responder { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var metodo = request.RequestUri!.Segments.Last();
            if (metodo == "ListarEstructurasReporte")
            {
                var respuesta = ContratosGrpcPrueba.Crear("Reportes.ListarEstructurasReporteRespuesta", ("exito", true));
                ContratosGrpcPrueba.Agregar(respuesta, "estructuras", ContratosGrpcPrueba.Crear(
                    "Reportes.EstructuraReporteDatos", ("estructura_id", Guid.CreateVersion7().ToString("D")),
                    ("codigo", "C01"), ("version_manual", "2.0"), ("formato", "ZIP_XML_MD5"),
                    ("aplicabilidad", "Todas las entidades"), ("vigente_desde", "2026-01-01"),
                    ("cantidad_campos", 10), ("cantidad_reglas_cuadre", 2)));
                return ContratosGrpcPrueba.Enmarcar(respuesta);
            }
            Assert.Equal("PrepararEstructura", metodo);
            Inicio.TrySetResult();
            if (DemorarPreparacion)
            {
                await Responder.Task;
            }

            return ContratosGrpcPrueba.Enmarcar(ContratosGrpcPrueba.Crear("Reportes.PrepararEstructuraRespuesta",
                ("exito", true), ("resultado", ContratosGrpcPrueba.Crear("Reportes.EstructuraPreparadaDatos",
                    ("reporte_emitido_id", Guid.CreateVersion7().ToString("D")), ("codigo_estructura", "C01"),
                    ("version", 1), ("estado", "GENERADO"), ("validado", true),
                    ("contenido_base64", Convert.ToBase64String("archivo"u8.ToArray()))))));
        }
    }
}
