using Microsoft.Extensions.Logging;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Presentation.Messages;
using SICAFIN.Desktop.ViewModels;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// Bloque de calidad de presentación: los errores inesperados se registran y no exponen
/// texto técnico, y las cargas de una pantalla se cancelan al dejar de mostrarse.
/// </summary>
public sealed class CicloVidaYErroresTests
{
    private sealed class LoggerCaptura<T> : ILogger<T>
    {
        public List<(LogLevel Nivel, string Mensaje, Exception? Error)> Entradas { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
            => Entradas.Add((logLevel, formatter(state, exception), exception));
    }

    private sealed class PantallaPrueba : ViewModelBase
    {
        public CancellationToken Token => TokenVida;

        public void Lanzar(Func<CancellationToken, Task> carga, Action<Exception> alFallar)
            => IniciarCarga(carga, alFallar);

        public Task OperarAsync(Func<Task> operacion, Action<Exception> alFallar, Func<bool>? vigente = null)
            => EjecutarOperacionAsync(operacion, alFallar, tragarCancelacion: false, sigueVigente: vigente);

        public void CancelarReemplazable() => FinalizarOperacionCancelada();
    }

    [Fact]
    public async Task CargaAnterior_ErrorTrasSalirYReactivar_NoNotificaEnLaNuevaVida()
    {
        var pantalla = new PantallaPrueba();
        var respuesta = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Exception? reportado = null;
        pantalla.Lanzar(_ => respuesta.Task, ex => reportado = ex);
        var cargaAnterior = pantalla.CargaActual;

        pantalla.Desactivar();
        pantalla.Activar();
        respuesta.SetException(new InvalidOperationException("Fallo de una carga anterior"));
        await cargaAnterior;

        Assert.Null(reportado);
        Assert.False(pantalla.Token.IsCancellationRequested);
    }

    [Fact]
    public async Task OperacionAnterior_CanceladaYTerminadaTrasReactivar_NoNotificaErrorEnLaNuevaVida()
    {
        var pantalla = new PantallaPrueba();
        var anterior = pantalla.Token;
        var finalizar = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Exception? reportado = null;
        var operacion = pantalla.OperarAsync(async () =>
        {
            await finalizar.Task;
            anterior.ThrowIfCancellationRequested();
        }, ex => reportado = ex);

        pantalla.Desactivar();
        pantalla.Activar();
        finalizar.SetResult();
        await operacion;

        Assert.True(anterior.IsCancellationRequested);
        Assert.False(pantalla.Token.IsCancellationRequested);
        Assert.Null(reportado);
        Assert.False(pantalla.IsBusy);
    }

    [Fact]
    public async Task OperacionesSimultaneas_MantienenOcupadoHastaFinalizarLaUltima()
    {
        var pantalla = new PantallaPrueba();
        var primera = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var segunda = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tareaPrimera = pantalla.OperarAsync(() => primera.Task, _ => Assert.Fail("Error inesperado"));
        var tareaSegunda = pantalla.OperarAsync(() => segunda.Task, _ => Assert.Fail("Error inesperado"));
        primera.SetResult();
        await tareaPrimera;
        Assert.True(pantalla.IsBusy);
        segunda.SetResult();
        await tareaSegunda;
        Assert.False(pantalla.IsBusy);
    }

    [Fact]
    public async Task CancelarBusqueda_NoLiberaOtraOperacionVigente()
    {
        var pantalla = new PantallaPrueba();
        var busqueda = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var guardado = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var vigente = true;
        var tareaBusqueda = pantalla.OperarAsync(() => busqueda.Task, _ => Assert.Fail("Error inesperado"), () => vigente);
        var tareaGuardado = pantalla.OperarAsync(() => guardado.Task, _ => Assert.Fail("Error inesperado"));
        vigente = false;
        pantalla.CancelarReemplazable();
        Assert.True(pantalla.IsBusy);
        guardado.SetResult();
        await tareaGuardado;
        Assert.False(pantalla.IsBusy);
        busqueda.SetResult();
        await tareaBusqueda;
        Assert.False(pantalla.IsBusy);
    }

    // ── Errores inesperados ──────────────────────────────────────────────

    [Fact]
    public void MostrarErrorInesperado_RegistraExcepcionYMuestraMensajeAmigableConReferencia()
    {
        var logger = new LoggerCaptura<NavigationStore>();
        using var store = new NavigationStore(logger);
        var error = new InvalidOperationException("SQLite Error 5: 'database is locked'.");

        store.MostrarErrorInesperado(error, "Exportar balance");

        var entrada = Assert.Single(logger.Entradas);
        Assert.Equal(LogLevel.Error, entrada.Nivel);
        Assert.Same(error, entrada.Error);
        Assert.Contains("Exportar balance", entrada.Mensaje, StringComparison.Ordinal);

        Assert.True(store.HayNotificacionAbierta);
        Assert.False(store.EsNotificacionExitosa);
        Assert.Equal("Exportar balance", store.TituloNotificacion);
        Assert.DoesNotContain("SQLite", store.MensajeNotificacion, StringComparison.Ordinal);

        // La referencia mostrada al operador es la misma que queda en el log.
        var referencia = store.MensajeNotificacion.Split(' ')[^1].TrimEnd('.');
        Assert.Equal(8, referencia.Length);
        Assert.Contains(referencia, entrada.Mensaje, StringComparison.Ordinal);
    }

    [Fact]
    public void MostrarErrorInesperado_TrasDisposeSoloRegistraYNoLanza()
    {
        var logger = new LoggerCaptura<NavigationStore>();
        var store = new NavigationStore(logger);
        store.Dispose();

        var ex = Record.Exception(() => store.MostrarErrorInesperado(new InvalidOperationException("x")));

        Assert.Null(ex);
        Assert.Single(logger.Entradas);
    }

    [Fact]
    public void ErroresInesperados_ReferenciasDistintasPorError()
    {
        var logger = new LoggerCaptura<NavigationStore>();

        var a = ErroresInesperados.Registrar(logger, new InvalidOperationException("a"));
        var b = ErroresInesperados.Registrar(logger, new InvalidOperationException("b"));

        Assert.NotEqual(a, b);
    }

    // ── Ciclo de vida de pantallas ───────────────────────────────────────

    [Fact]
    public void Navegar_DesactivaLaPantallaAnteriorYCancelaSusCargas()
    {
        using var store = new NavigationStore();
        var anterior = new PantallaPrueba();
        store.CurrentViewModel = anterior;
        var token = anterior.Token;

        store.CurrentViewModel = new PantallaPrueba();

        Assert.True(token.IsCancellationRequested);
    }

    [Fact]
    public void CerrarModal_DesactivaElModal()
    {
        using var store = new NavigationStore();
        var modal = new PantallaPrueba();
        store.ShowModal(modal);

        store.CloseModal();

        Assert.True(modal.Token.IsCancellationRequested);
    }

    [Fact]
    public void ClearDeSesion_DesactivaPantallaYModal()
    {
        using var store = new NavigationStore();
        var pantalla = new PantallaPrueba();
        var modal = new PantallaPrueba();
        store.CurrentViewModel = pantalla;
        store.ShowModal(modal);

        store.Clear();

        Assert.True(pantalla.Token.IsCancellationRequested);
        Assert.True(modal.Token.IsCancellationRequested);
    }

    [Fact]
    public void Reactivar_RenuevaElTokenDeVida()
    {
        using var store = new NavigationStore();
        var pantalla = new PantallaPrueba();
        store.CurrentViewModel = pantalla;
        store.CurrentViewModel = null;
        Assert.True(pantalla.Token.IsCancellationRequested);

        store.CurrentViewModel = pantalla;

        Assert.False(pantalla.Token.IsCancellationRequested);
    }

    [Fact]
    public async Task IniciarCarga_CanceladaAlSalir_NoReportaError()
    {
        using var store = new NavigationStore();
        var pantalla = new PantallaPrueba();
        store.CurrentViewModel = pantalla;
        var iniciada = new TaskCompletionSource();
        var terminada = new TaskCompletionSource();
        Exception? reportado = null;

        pantalla.Lanzar(async ct =>
        {
            try
            {
                iniciada.SetResult();
                await Task.Delay(Timeout.Infinite, ct);
            }
            finally
            {
                terminada.SetResult();
            }
        }, ex => reportado = ex);

        await iniciada.Task;
        store.CurrentViewModel = new PantallaPrueba();
        await terminada.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await Task.Yield();

        Assert.Null(reportado);
    }

    [Fact]
    public async Task IniciarCarga_ErrorInesperado_SeDerivaAlManejador()
    {
        var pantalla = new PantallaPrueba();
        var reportado = new TaskCompletionSource<Exception>();

        pantalla.Lanzar(_ => throw new InvalidOperationException("boom"), ex => reportado.SetResult(ex));

        var ex = await reportado.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal("boom", ex.Message);
    }

    [Fact]
    public async Task EjecutarOperacion_CancelacionPorSalirDeLaPantalla_SeTragaAunqueNoSeTragueLaCooperativa()
    {
        using var store = new NavigationStore();
        var pantalla = new PantallaPrueba();
        store.CurrentViewModel = pantalla;
        store.CurrentViewModel = null;
        Exception? reportado = null;

        await pantalla.OperarAsync(
            () => Task.FromCanceled(pantalla.Token), ex => reportado = ex);

        Assert.Null(reportado);
        Assert.False(pantalla.IsBusy);
    }
}
