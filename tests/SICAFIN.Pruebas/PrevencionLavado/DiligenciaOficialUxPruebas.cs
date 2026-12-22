using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.PrevencionLavado;

[Trait("Categoria", "Escritorio")]
public sealed class DiligenciaOficialUxPruebas
{
    [Theory]
    [InlineData(620)]
    [InlineData(1080)]
    [InlineData(1560)]
    public Task PantallasConservanFlujosYNoExponenUuid(int ancho) => SesionAvalonia.EjecutarAsync(() =>
    {
        using var canal = new CanalServicio(new TransporteSinRespuestas());
        canal.EstablecerSesion("sesion-prueba");
        using var diligencia = new PantallaDebidaDiligenciaYLicitudViewModel(canal);
        using var oficial = new PantallaOficialYPlanPrevencionViewModel(canal);
        diligencia.PersonaId = Guid.CreateVersion7().ToString("D");
        oficial.PersonaId = Guid.CreateVersion7().ToString("D");
        Assert.DoesNotContain(diligencia.PersonaId, diligencia.ResumenPersona, StringComparison.Ordinal);
        Assert.DoesNotContain(oficial.PersonaId, oficial.ResumenPersona, StringComparison.Ordinal);

        var vistas = new Control[]
        {
            new PantallaDebidaDiligenciaYLicitud { DataContext = diligencia },
            new PantallaOficialYPlanPrevencion { DataContext = oficial },
        };
        foreach (var vista in vistas)
        {
            var ventana = new Window { Content = vista, Width = ancho, Height = 900 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(vista is PantallaDebidaDiligenciaYLicitud ? 3 : 0,
                    ventana.GetVisualDescendants().OfType<TabItem>().Count());
            }
            finally
            {
                ventana.Close();
            }
        }

        return Task.CompletedTask;
    });

    private sealed class TransporteSinRespuestas : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("La prueba de estructura no debe invocar servicios.");
    }
}
