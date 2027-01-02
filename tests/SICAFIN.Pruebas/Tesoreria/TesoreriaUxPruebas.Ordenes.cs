using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Tesoreria;

[Trait("Categoria", "Escritorio")]
public sealed partial class TesoreriaUxPruebas
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task OrdenEditadaTrasConfirmarNoEnvia(bool ingreso) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var handler = new TransporteOrdenes();
            using var canal = new CanalServicio(handler);
            canal.EstablecerSesion("sesion-prueba");
            using var modelo = new PantallaOrdenesTesoreriaViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            if (ingreso)
            {
                modelo.TurnoIngresoId = Guid.CreateVersion7().ToString();
                modelo.PersonaEntregaId = Guid.CreateVersion7().ToString();
                modelo.QuienEntregaNombre = "Ana";
                modelo.ConceptoIngreso = "Ingreso";
                modelo.MontoIngresoTexto = "10.00";
                modelo.RegistrarOrdenIngresoCommand.Execute(null);
                Assert.True(modelo.MostrarConfirmacion);
                modelo.OrigenFondosLicitud = "Origen cambiado";
            }
            else
            {
                modelo.TurnoPagoId = Guid.CreateVersion7().ToString();
                modelo.PersonaBeneficiarioId = Guid.CreateVersion7().ToString();
                modelo.BeneficiarioNombre = "Ana";
                modelo.ConceptoPago = "Pago";
                modelo.DocumentoSoportePago = "Factura";
                modelo.MontoPagoTexto = "10.00";
                modelo.RegistrarOrdenPagoCommand.Execute(null);
                Assert.True(modelo.MostrarConfirmacion);
                modelo.CodigoCuentaPago = "Cuenta cambiada";
            }

            await modelo.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.False(modelo.MostrarConfirmacion);
            Assert.Equal(0, handler.Llamadas);
        });

    [Fact]
    public Task EditarDocumentoCancelaBusquedaYDescartaResultado() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var handler = new TransporteOrdenes();
            using var canal = new CanalServicio(handler);
            canal.EstablecerSesion("sesion-prueba");
            using var modelo = new PantallaOrdenesTesoreriaViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            modelo.IdentificacionBeneficiarioBusqueda = "0123456789";
            modelo.PersonaBeneficiarioId = Guid.CreateVersion7().ToString();
            var busqueda = modelo.BuscarBeneficiarioCommand.ExecuteAsync(null);
            await handler.Iniciada.Task.WaitAsync(TimeSpan.FromSeconds(5));
            modelo.IdentificacionBeneficiarioBusqueda = "0987654321";
            await busqueda.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.True(handler.Cancelada.Task.IsCompleted);
            Assert.Empty(modelo.PersonaBeneficiarioId);
            Assert.Empty(modelo.NombreBeneficiarioEncontrado);
            Assert.False(modelo.BuscandoBeneficiario);
        });

    private sealed class TransporteOrdenes : HttpMessageHandler
    {
        private int _llamadas;
        public int Llamadas => Volatile.Read(ref _llamadas);
        public TaskCompletionSource Iniciada { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Cancelada { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _llamadas);
            using var registro = cancellationToken.Register(() => Cancelada.TrySetResult());
            Iniciada.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            throw new InvalidOperationException("La solicitud no debe completarse.");
        }
    }
}
