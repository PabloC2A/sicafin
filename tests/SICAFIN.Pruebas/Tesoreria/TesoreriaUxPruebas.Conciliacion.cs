using System.Net.Http;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Controles.Tablas;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Tesoreria;

[Trait("Categoria", "Escritorio")]
public sealed partial class TesoreriaUxPruebas
{
    [Theory]
    [InlineData(620)]
    [InlineData(1080)]
    [InlineData(1560)]
    public Task ConciliacionPobladaEnTresAnchos(int ancho) => SesionAvalonia.EjecutarAsync(() =>
    {
        using var canal = new CanalServicio(new HttpClientHandler());
        using var modelo = new PantallaConciliacionBancariaViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        modelo.MovimientosEntrada.Add(new("DEPOSITO", "2026-12-01", 123456, "$ 1.234,56", "Referencia bancaria larga", ""));
        modelo.PaginadorPartidas.RefrescarFuente([
            new("DEPOSITO", "2026-12-01", "$ 1.234,56", "Referencia bancaria larga", "Banco", "Descripción extensa de conciliación"),
        ]);
        var vista = new PantallaConciliacionBancaria { DataContext = modelo };
        var ventana = new Window { Content = vista, Width = ancho, Height = 1000 };
        try
        {
            ventana.Show();
            Dispatcher.UIThread.RunJobs();
            VerificarTabla(vista, ancho);
            modelo.IndicePestana = 1;
            Dispatcher.UIThread.RunJobs();
            VerificarTabla(vista, ancho);
        }
        finally
        {
            ventana.Content = null;
            ventana.Close();
        }
        return Task.CompletedTask;
    });

    private static void VerificarTabla(UserControl vista, int ancho)
    {
        var tabla = Assert.Single(vista.GetVisualDescendants().OfType<TablaEstandar>(), t => t.IsEffectivelyVisible);
        Assert.Single(Assert.Single(tabla.GetVisualDescendants().OfType<ListBox>()).Items);
        Assert.True(tabla.Bounds.Width > 0 && tabla.Bounds.Width <= ancho);
        Assert.Equal(ancho == 620, tabla.AnchoContenido > tabla.Bounds.Width + 1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ConsultaAnteriorNoRepueblaConciliacion(bool desmontar) => SesionAvalonia.EjecutarAsync(async () =>
    {
        using var transporte = new TransporteConciliacionTardia();
        using var canal = new CanalServicio(transporte);
        canal.EstablecerSesion("sesion-conciliacion");
        using var modelo = new PantallaConciliacionBancariaViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        modelo.ConciliacionConsultaId = Guid.CreateVersion7().ToString("D");
        var consulta = modelo.ConsultarConciliacionBancariaCommand.ExecuteAsync(null);
        await transporte.Inicio.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        if (desmontar)
        {
            modelo.AlDesmontarVista();
        }
        else
        {
            modelo.ConciliacionConsultaId = Guid.CreateVersion7().ToString("D");
        }
        transporte.Responder.TrySetResult();
        await consulta.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Empty(modelo.ResumenConciliacion);
        Assert.True(modelo.PaginadorPartidas.Vacio);
        Assert.Null(canal.Operativo.UltimaConciliacionId);
    });

    private sealed class TransporteConciliacionTardia : HttpMessageHandler
    {
        public TaskCompletionSource Inicio { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Responder { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.EndsWith("/ConsultarConciliacionBancaria", request.RequestUri!.AbsolutePath, StringComparison.Ordinal);
            Inicio.TrySetResult();
            await Responder.Task;
            return ContratosGrpcPrueba.Enmarcar(ContratosGrpcPrueba.Crear(
                "Tesoreria.ConsultarConciliacionBancariaRespuesta", ("exito", true),
                ("conciliacion", ContratosGrpcPrueba.Crear("Tesoreria.ConciliacionBancariaContrato",
                    ("conciliacion_id", Guid.CreateVersion7().ToString("D")),
                    ("cuenta_inst_id", Guid.CreateVersion7().ToString("D")), ("periodo", "2026-12")))));
        }
    }
}
