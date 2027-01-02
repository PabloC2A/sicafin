using System.Net.Http;
using Avalonia.Controls;
using Avalonia.Threading;
using Microsoft.Extensions.Time.Testing;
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
        using var transporte = new TransporteListado(ct);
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

    [Fact]
    public async Task BusquedaSeDifere300MsYCancelaMientrasSeEscribe()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 12, 4, 15, 0, 0, TimeSpan.Zero));
        using var transporte = new TransporteDebounceListado();
        var sesion = new ConstructorSesionEscritorio().ConServidor(transporte).ConReloj(reloj)
            .ConCapacidades(CatalogoPermisos.ConcederCredito);
        using var canal = sesion.ConstruirCanal();
        using var modelo = sesion.PrepararPantalla(new PantallaListadoCreditoViewModel(canal));

        modelo.Busqueda = "Ana";
        reloj.Advance(TimeSpan.FromMilliseconds(299));
        Assert.Equal(0, transporte.Consultas);

        modelo.Busqueda = "Anabel";
        reloj.Advance(TimeSpan.FromMilliseconds(299));
        Assert.Equal(0, transporte.Consultas);

        var espera = transporte.SiguienteConsulta();
        reloj.Advance(TimeSpan.FromMilliseconds(1));
        await espera.WaitAsync(TimeSpan.FromSeconds(5), ct);
        Assert.Equal(1, transporte.Consultas);

        modelo.Busqueda = " Anabel ";
        reloj.Advance(TimeSpan.FromMilliseconds(300));
        await Task.Yield();
        Assert.Equal(1, transporte.Consultas);

        modelo.Busqueda = "Inmediata";
        await modelo.BuscarCommand.ExecuteAsync(null);
        Assert.Equal(2, transporte.Consultas);

        reloj.Advance(TimeSpan.FromMilliseconds(300));
        await Task.Yield();
        Assert.Equal(2, transporte.Consultas);
    }

    [Fact]
    public Task BorrarBusquedaAntesDe300MsRecuperaElListadoSinFiltro() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var ct = TestContext.Current.CancellationToken;
            var reloj = new FakeTimeProvider();
            using var transporte = new TransporteDebounceListado();
            var sesion = new ConstructorSesionEscritorio().ConServidor(transporte).ConReloj(reloj)
                .ConCapacidades(CatalogoPermisos.ConcederCredito);
            using var canal = sesion.ConstruirCanal();
            using var modelo = sesion.PrepararPantalla(new PantallaListadoCreditoViewModel(canal));
            await modelo.BuscarCommand.ExecuteAsync(null).WaitAsync(ct);
            Assert.Equal("OP-203", Assert.Single(modelo.Filas).Referencia);

            modelo.Busqueda = "Ana";
            Assert.Empty(modelo.Filas);
            reloj.Advance(TimeSpan.FromMilliseconds(299));
            modelo.Busqueda = string.Empty;
            var recargada = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            modelo.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(modelo.Cargando) && !modelo.Cargando && modelo.HayFilas)
                {
                    recargada.TrySetResult();
                }
            };

            reloj.Advance(TimeSpan.FromMilliseconds(300));
            await recargada.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
            Assert.Equal(2, transporte.Consultas);
            Assert.Equal("OP-203", Assert.Single(modelo.Filas).Referencia);
        });

    private sealed class TransporteDebounceListado : HttpMessageHandler
    {
        private readonly Lock _sincronizacion = new();
        private readonly Queue<TaskCompletionSource> _esperas = new();
        private int _consultas;

        public int Consultas
        {
            get
            {
                lock (_sincronizacion)
                {
                    return _consultas;
                }
            }
        }

        public Task SiguienteConsulta()
        {
            var espera = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (_sincronizacion)
            {
                _esperas.Enqueue(espera);
            }
            return espera.Task;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            lock (_sincronizacion)
            {
                _consultas++;
                if (_esperas.Count > 0)
                {
                    _esperas.Dequeue().TrySetResult();
                }
            }
            var respuesta = new ListarCreditoYSolicitudesRespuesta { Exito = true, TotalRegistros = 1 };
            respuesta.Filas.Add(new FilaCreditoYSolicitud
            {
                CreditoId = Guid.CreateVersion7().ToString("D"),
                NumeroOperacion = "OP-203",
            });
            return Task.FromResult(ContratosGrpcPrueba.Enmarcar(respuesta));
        }
    }

    private sealed class TransporteListado(CancellationToken ctPrueba) : HttpMessageHandler
    {
        public int TamanoPagina { get; private set; }

        public TaskCompletionSource Iniciada { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Cancelada { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            using var registro = cancellationToken.Register(() => Cancelada.TrySetResult());
            byte[] cuerpo = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            TamanoPagina = ListarCreditoYSolicitudesSolicitud.Parser.ParseFrom(cuerpo[5..]).TamanoPagina;
            Iniciada.TrySetResult();
            await Cancelada.Task.WaitAsync(TimeSpan.FromSeconds(10), ctPrueba);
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
