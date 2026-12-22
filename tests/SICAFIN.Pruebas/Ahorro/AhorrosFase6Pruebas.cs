using System.Net.Http;
using Avalonia.Threading;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Ahorro;

[Trait("Categoria", "Escritorio")]
public sealed class AhorrosFase6Pruebas
{
    [Theory]
    [InlineData("VIGENTE", "JUDICIAL", true)]
    [InlineData("VIGENTE", "RETENCION_PLA", true)]
    [InlineData("VIGENTE", "GARANTE", false)]
    [InlineData("LIBERADO", "JUDICIAL", false)]
    public void TrasladoSoloDisponibleParaMedidasVigentesAplicables(string estado, string tipo, bool esperado)
    {
        var fila = new FilaBloqueoTabla("id", tipo, "", "", "", estado, "oficio", "");
        Assert.Equal(esperado, fila.PuedeTrasladar);
    }

    [Theory]
    [InlineData("ACTIVA", "Activa")]
    [InlineData("BLOQUEADA", "Bloqueada")]
    [InlineData("DESCONOCIDO", "Sin estado")]
    public void CuentaPresentaEstadoLegible(string estado, string etiqueta)
    {
        var fila = new FilaCuentaAhorroPadron("id", "123", "socio", "Titular", "Producto", "$ 0.00", estado, "2026-12-01");
        Assert.Equal(etiqueta, fila.EstadoVisible);
    }

    [Fact]
    public void EscriturasDeAhorroRequierenCapacidadesExplicitas()
    {
        using var canal = new CanalServicio(new HttpClientHandler());
        using var apertura = new PantallaAperturaAhorroViewModel(canal);
        using var bloqueos = new PantallaBloqueosCuentaViewModel(canal);
        Assert.False(apertura.PuedeAbrirCuenta);
        Assert.False(bloqueos.PuedeGestionarBloqueos);

        var sesion = new ConstructorSesionEscritorio()
            .ConCapacidades(CatalogoPermisos.AbrirCuentaDeAhorro, CatalogoPermisos.AplicarOrdenJudicialAUnaCuenta);
        sesion.PrepararPantalla(apertura);
        sesion.PrepararPantalla(bloqueos);
        Assert.True(apertura.PuedeAbrirCuenta);
        Assert.True(bloqueos.PuedeGestionarBloqueos);
    }

    [Fact]
    public void AperturaUsaPaginadorDeOchoYNavegaADestinos()
    {
        using var transporte = new HttpClientHandler();
        using var canal = new CanalServicio(transporte);
        using var modelo = new PantallaAperturaAhorroViewModel(canal);
        var fila = new FilaCuentaAhorroPadron("cta-1", "001", "soc-1", "Ana Pérez", "Vista", "$ 10.00", "ACTIVA", "2026-12-01");
        var recibidos = new List<(DestinoCuentaAhorro Destino, FilaCuentaAhorroPadron Fila)>();
        modelo.SolicitarNavegacion = (destino, item) => recibidos.Add((destino, item));

        Assert.Equal(8, modelo.PaginadorCuentas.TamanoPagina);
        Assert.NotNull(modelo.BuscadorSocio);

        modelo.AbrirOperacionesCommand.Execute(fila);
        modelo.AbrirBloqueosCommand.Execute(fila);

        Assert.Equal(2, recibidos.Count);
        Assert.Equal(DestinoCuentaAhorro.Operaciones, recibidos[0].Destino);
        Assert.Equal(DestinoCuentaAhorro.Bloqueos, recibidos[1].Destino);
        Assert.Same(fila, recibidos[0].Fila);
        Assert.Same(fila, recibidos[1].Fila);
    }

    [Fact]
    public async Task BusquedaSeDifere300MsYCancelaMientrasSeEscribe()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 12, 4, 15, 0, 0, TimeSpan.Zero));
        using var transporte = new TransporteDebounceAhorro();
        var sesion = new ConstructorSesionEscritorio().ConServidor(transporte).ConReloj(reloj);
        using var canal = sesion.ConstruirCanal();
        using var modelo = sesion.PrepararPantalla(new PantallaAperturaAhorroViewModel(canal));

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
        await modelo.BuscarListadoCommand.ExecuteAsync(null);
        Assert.Equal(2, transporte.Consultas);

        reloj.Advance(TimeSpan.FromMilliseconds(300));
        await Task.Yield();
        Assert.Equal(2, transporte.Consultas);
    }

    [Fact]
    public Task BloqueosAbreModalContextualDeFila() => SesionAvalonia.EjecutarAsync(() =>
    {
        using var transporte = new HttpClientHandler();
        using var canal = new CanalServicio(transporte);
        canal.EstablecerSesion("sesion-bloqueos-prueba");
        using var modelo = new PantallaBloqueosCuentaViewModel(canal);
        var sesion = new ConstructorSesionEscritorio().ConCapacidades(CatalogoPermisos.AplicarOrdenJudicialAUnaCuenta);
        sesion.PrepararPantalla(modelo);
        Dispatcher.UIThread.RunJobs();
        Assert.True(modelo.PuedeEditar);
        var fila = new FilaBloqueoTabla("blq-1", "RETENCION_PLA", "TOTAL", "$ 10.00", "$ 10.00", "VIGENTE", "OF-1", "");

        modelo.AbrirGestionBloqueoCommand.Execute(fila);
        var ratificar = Assert.IsType<FormularioGestionBloqueoCuenta>(modelo.ModeloFormularioFlotante);
        Assert.Equal(AccionGestionBloqueo.Ratificar, ratificar.Accion);

        modelo.AbrirLevantamientoBloqueoCommand.Execute(fila);
        var levantar = Assert.IsType<FormularioGestionBloqueoCuenta>(modelo.ModeloFormularioFlotante);
        Assert.Equal(AccionGestionBloqueo.Levantar, levantar.Accion);

        modelo.AbrirTrasladoBloqueoCommand.Execute(fila);
        var trasladar = Assert.IsType<FormularioGestionBloqueoCuenta>(modelo.ModeloFormularioFlotante);
        Assert.Equal(AccionGestionBloqueo.Trasladar, trasladar.Accion);

        return Task.CompletedTask;
    });

    private sealed class TransporteDebounceAhorro : HttpMessageHandler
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
            return Task.FromResult(ContratosGrpcPrueba.Enmarcar(new SICAFIN.Contratos.Socios.ListarCuentasAhorroRespuesta { Exito = true }));
        }
    }
}
