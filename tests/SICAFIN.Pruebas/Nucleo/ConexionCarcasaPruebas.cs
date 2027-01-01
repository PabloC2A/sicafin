using Avalonia.Threading;
using Grpc.Core;
using SICAFIN.Contratos.Socios;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Pruebas.Comun;
using Xunit;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Escritorio")]
public sealed class ConexionCarcasaPruebas
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ReintentarConexion_DistingueElCorteAnteriorDeUnaNuevaDesconexion(bool fallaRecarga) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var ct = TestContext.Current.CancellationToken;
            using var transporte = new TransporteConexion();
            using var composicion = new Composicion(transporte);
            var principal = composicion.ModeloPrincipal;
            var padron = Assert.Single(composicion.Catalogo.Pantallas.OfType<PantallaSociosViewModel>());
            new ConstructorSesionEscritorio().ConCapacidades(SICAFIN.Contratos.Comun.CatalogoPermisos.RegistrarPersona)
                .PrepararPantalla(padron);
            composicion.Canal.EstablecerSesion("sesion-prueba");
            principal.Pantallas = [padron];
            principal.EstaAutenticado = true;
            principal.PantallaActiva = padron;

            await padron.ConsultarPadronCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            Assert.True(principal.MostrarDialogoConexion);
            var reintento = principal.ReintentarConexionCommand.ExecuteAsync(null);
            await transporte.SondaIniciada.Task.WaitAsync(ct);

            // Una segunda llamada del mismo corte falla antes de confirmar la conexión.
            var cliente = composicion.Canal.Cliente<ServicioSocios.ServicioSociosClient>();
            await Assert.ThrowsAsync<RpcException>(async () =>
            {
                using var consulta = cliente.ListarPadronSociosAsync(new ListarPadronSociosSolicitud(), cancellationToken: ct);
                await consulta.ResponseAsync;
            });

            Dispatcher.UIThread.RunJobs();
            transporte.Disponible = !fallaRecarga;
            var respuesta = ServidorGrpcSimulado.CrearRespuestaError(StatusCode.Unauthenticated);
            respuesta.TrailingHeaders.Add("codigo-error", "E-SEG-SESION");
            transporte.RespuestaSonda.SetResult(respuesta);
            await reintento.WaitAsync(ct);
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(fallaRecarga, principal.MostrarDialogoConexion);
            Assert.Equal(!fallaRecarga, padron.PadronConsultado);
        });

    private sealed class TransporteConexion : HttpMessageHandler
    {
        public TaskCompletionSource SondaIniciada { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource<HttpResponseMessage> RespuestaSonda { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool Disponible { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri?.AbsolutePath.EndsWith("/ConsultarEstadoComando", StringComparison.Ordinal) == true)
            {
                SondaIniciada.TrySetResult();
                return RespuestaSonda.Task.WaitAsync(cancellationToken);
            }

            return Task.FromResult(Disponible
                ? ServidorGrpcSimulado.CrearRespuestaOk(new ListarPadronSociosRespuesta { Exito = true })
                : ServidorGrpcSimulado.CrearRespuestaError(StatusCode.Unavailable));
        }
    }
}
