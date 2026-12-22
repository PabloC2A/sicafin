using System.Net.Http;
using Avalonia.Controls;
using Avalonia.Threading;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Credito;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Credito;

[Trait("Categoria", "Escritorio")]
public sealed class ListadoCreditoEscritorioPruebas
{
    [Fact]
    public void Fila_MuestraReferenciaYEstadoSinExponerIds()
    {
        var id = Guid.CreateVersion7().ToString("D");
        var fila = new FilaListadoCredito(string.Empty, id, string.Empty, "Socio", "****1234", "EN_ANALISIS", 100);
        Assert.StartsWith("Solicitud · ", fila.Referencia);
        Assert.DoesNotContain(id, fila.Referencia);
        Assert.Equal(id, fila.SolicitudId);
        Assert.Equal("En análisis", fila.EtiquetaEstado);
        Assert.Equal("OP-123", (fila with { NumeroOperacion = "OP-123" }).Referencia);
    }

    [Fact]
    public void AbrirFilaDeCredito_EnrutaACobroSoloConPermisoDeCobro()
    {
        using var canal = new CanalServicio(new HttpClientHandler());
        using var modelo = new PantallaListadoCreditoViewModel(canal);
        var creditoId = Guid.CreateVersion7().ToString("D");
        var fila = new FilaListadoCredito(creditoId, Guid.CreateVersion7().ToString("D"), "OP-203", "Socio", "****1234", "VIGENTE", 100);
        DestinoListadoCredito? destino = null;
        var referencia = string.Empty;
        modelo.SolicitarNavegacion = (valor, id) =>
        {
            destino = valor;
            referencia = id;
        };

        modelo.AplicarSesion(new ConstructorSesionEscritorio()
            .ConCapacidades(CatalogoPermisos.CobrarCuotaDeCredito)
            .ConstruirContextoSesion());
        Assert.True(modelo.PuedeCobrarCuota);
        modelo.AbrirFila(fila);

        Assert.Equal(DestinoListadoCredito.CobrarCuota, destino);
        Assert.Equal("OP-203", referencia);
        Assert.DoesNotContain(creditoId, referencia, StringComparison.OrdinalIgnoreCase);

        destino = null;
        modelo.AplicarSesion(new ConstructorSesionEscritorio().ConstruirContextoSesion());
        Assert.False(modelo.PuedeCobrarCuota);
        modelo.AbrirFila(fila);
        Assert.Null(destino);
    }

    [Fact]
    public async Task CambiarBusquedaCancelaLaConsultaSinRestaurarResultadosAnteriores()
    {
        var ct = TestContext.Current.CancellationToken;
        using var transporte = new TransporteListado();
        var sesion = new ConstructorSesionEscritorio().ConServidor(transporte).ConCapacidades(CatalogoPermisos.ConcederCredito);
        using var canal = sesion.ConstruirCanal();
        using var modelo = sesion.PrepararPantalla(new PantallaListadoCreditoViewModel(canal));
        modelo.Busqueda = "Anterior";

        var consulta = modelo.BuscarCommand.ExecuteAsync(null);
        await transporte.Iniciada.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);

        modelo.Busqueda = "Nueva";
        await transporte.Cancelada.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
        await consulta.WaitAsync(TimeSpan.FromSeconds(5), ct);

        Assert.Empty(modelo.Filas);
        Assert.Equal("Nueva", modelo.Busqueda);
        Assert.False(modelo.Cargando);
        Assert.Empty(modelo.ErrorListado);
        Assert.Equal(8, transporte.TamanoPagina);
    }

    private sealed class TransporteListado : HttpMessageHandler
    {
        public int TamanoPagina { get; private set; }

        public TaskCompletionSource Iniciada { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Cancelada { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            using var registro = cancellationToken.Register(() => Cancelada.TrySetResult());
            byte[] cuerpo = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            TamanoPagina = ListarCreditoYSolicitudesPeticion.Parser.ParseFrom(cuerpo[5..]).TamanoPagina;
            Iniciada.TrySetResult();
            await Cancelada.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            return ContratosGrpcPrueba.Enmarcar(new ListarCreditoYSolicitudesRespuesta
            {
                Exito = true,
                TotalRegistros = 1,
                Filas = { new FilaCreditoYSolicitud { NumeroOperacion = "OP-ANTERIOR", Estado = "VIGENTE" } }
            });
        }
    }

    [Theory]
    [InlineData(620)]
    [InlineData(1080)]
    [InlineData(1560)]
    public Task ListadoInicial_SeRenderizaEnAnchosDisponibles(double ancho) =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            var vista = new PantallaListadoCredito();
            var ventana = new Window { Content = vista, Width = ancho, Height = 800 };
            try
            {
                ventana.Show();
                ventana.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                Assert.True(vista.Bounds.Width > 0);
                Assert.True(vista.Bounds.Height > 0);
            }
            finally
            {
                ventana.Close();
            }
            return Task.CompletedTask;
        });
}
