using System.Net.Http;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Controles.Tablas;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Contabilidad;

public sealed partial class TesoreriaUxPruebas
{
    [Theory]
    [InlineData(620)]
    [InlineData(1080)]
    [InlineData(1560)]
    public Task CronogramaInversionPobladoEnTresAnchos(int ancho) => SesionAvalonia.EjecutarAsync(() =>
    {
        using var canal = new CanalServicio(new HttpClientHandler());
        using var modelo = new PantallaInversionesViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        modelo.PaginadorCronograma.RefrescarFuente([
            new(1, "2026-12-31", 30, "$ 1.234.567,89"),
            new(2, "2027-01-31", 31, "$ 2.345.678,90"),
        ]);
        var vista = new PantallaInversiones { DataContext = modelo };
        var ventana = new Window { Content = vista, Width = ancho, Height = 900 };
        try
        {
            ventana.Show();
            Dispatcher.UIThread.RunJobs();
            var tabla = Assert.Single(vista.GetVisualDescendants().OfType<TablaEstandar>(), t => t.IsEffectivelyVisible);
            var lista = Assert.Single(tabla.GetVisualDescendants().OfType<ListBox>());
            Assert.Equal(2, lista.Items.Count);
            Assert.True(tabla.Bounds.Width > 0 && tabla.Bounds.Width <= ancho);
            Assert.Equal(ancho == 620, tabla.AnchoContenido > tabla.Bounds.Width + 1);
        }
        finally { ventana.Close(); }
        return Task.CompletedTask;
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ConsultaAnteriorNoRepueblaInversion(bool desmontar) => SesionAvalonia.EjecutarAsync(async () =>
    {
        using var transporte = new TransporteInversionTardia();
        using var canal = new CanalServicio(transporte);
        canal.EstablecerSesion("sesion-inversion");
        using var modelo = new PantallaInversionesViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        modelo.InversionConsultaId = Guid.CreateVersion7().ToString("D");
        var consulta = modelo.ConsultarInversionCommand.ExecuteAsync(null);
        await transporte.Inicio.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        if (desmontar)
        {
            modelo.AlDesmontarVista();
        }
        else
        {
            modelo.InversionConsultaId = Guid.CreateVersion7().ToString("D");
        }

        transporte.Responder.TrySetResult();
        await consulta.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Empty(modelo.ResumenInversion);
        Assert.True(modelo.PaginadorCronograma.Vacio);
        Assert.False(modelo.ConsultaReintentable);
    });

    private sealed class TransporteInversionTardia : HttpMessageHandler
    {
        public TaskCompletionSource Inicio { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Responder { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.EndsWith("/ConsultarInversion", request.RequestUri!.AbsolutePath, StringComparison.Ordinal);
            Inicio.TrySetResult();
            await Responder.Task;
            var inversion = ContratosGrpcPrueba.Crear("Tesoreria.InversionContrato",
                ("inversion_id", Guid.CreateVersion7().ToString("D")),
                ("tipo", "PLAZO_FIJO"), ("estado", "VIGENTE"), ("comprobante", "COMP-001"));
            return ContratosGrpcPrueba.Enmarcar(ContratosGrpcPrueba.Crear(
                "Tesoreria.ConsultarInversionRespuesta", ("exito", true), ("inversion", inversion)));
        }
    }
}
