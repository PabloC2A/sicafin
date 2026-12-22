using System.Net;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.ProteccionDatos;

[Trait("Categoria", "Escritorio")]
public sealed class IncidentesUxPruebas
{
    [Theory]
    [InlineData(620)]
    [InlineData(1080)]
    [InlineData(1560)]
    public Task VistaConIncidentes_ConservaFilasYAccionesEnCadaAncho(int ancho) =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var canal = new CanalServicio(new TransporteSinRpc());
            using var modelo = new PantallaIncidentesSeguridadViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            modelo.TablaIncidentes.Cargar([
                new FilaTexto("Ref. A1234567", "Fuga de información", "17/12/2026", "Sí", "120", Guid.CreateVersion7().ToString()),
                new FilaTexto("Ref. B1234567", "Alteración", "16/12/2026", "No", "0", Guid.CreateVersion7().ToString())
            ]);
            var vista = new PantallaIncidentesSeguridad { DataContext = modelo };
            var ventana = new Window { Content = vista, Width = ancho, Height = 800 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(2, modelo.TablaIncidentes.Paginador.Elementos.Count);
                Assert.Contains(vista.GetLogicalDescendants().OfType<Button>(),
                    b => Equals(b.Content, "Registrar incidente") && b.Command == modelo.AbrirRegistrarIncidenteCommand);
                modelo.TablaIncidentes.Seleccionada = modelo.TablaIncidentes.Paginador.Elementos[0];
                Assert.Contains("Ref.", modelo.ResumenIncidenteSeleccionado);
                Assert.DoesNotContain(modelo.IncidenteId, modelo.ResumenIncidenteSeleccionado);
            }
            finally
            {
                ventana.Close();
            }
            return Task.CompletedTask;
        });

    [Fact]
    public Task CierreConSeleccionObsoleta_NoEnviaRpc() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteSinRpc();
            using var canal = new CanalServicio(transporte);
            using var modelo = new PantallaIncidentesSeguridadViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            modelo.IncidenteId = Guid.CreateVersion7().ToString();
            modelo.MedidasCorrectivasCierre = "Medidas definitivas";
            modelo.SolicitarCierreCommand.Execute(null);
            Assert.True(modelo.MostrarConfirmacion);
            modelo.IncidenteId = Guid.CreateVersion7().ToString();
            await modelo.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.Equal(0, transporte.Llamadas);
            Assert.False(modelo.MostrarConfirmacion);
        });

    private sealed class TransporteSinRpc : HttpMessageHandler
    {
        public int Llamadas { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Llamadas++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));
        }
    }
}
