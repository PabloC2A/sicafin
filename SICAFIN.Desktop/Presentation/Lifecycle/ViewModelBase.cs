using System;
using System.Diagnostics.CodeAnalysis;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;

namespace SICAFIN.Desktop.Presentation.Lifecycle;

/// <summary>
/// Base común de ViewModels de pantalla: centraliza IBusyState (Ocupado/IsBusy/BusyMessage)
/// para que cada pantalla no lo reimplemente por separado, y su ciclo de vida
/// (<see cref="ICicloVidaPantalla"/>): las cargas lanzadas con <see cref="IniciarCarga"/>
/// usan <see cref="TokenVida"/>, que se cancela cuando la pantalla deja de mostrarse.
/// </summary>
[SuppressMessage("Design", "CA1001:Types that own disposable fields should be disposable",
    Justification = "El CTS de vida no usa temporizador ni WaitHandle (no retiene recursos no administrados). "
        + "Hacer IDisposable al VM haría que el contenedor retenga cada pantalla Transient hasta el fin de la sesión.")]
public abstract partial class ViewModelBase : SICAFIN.Desktop.Presentation.Validation.ObservableViewModel, IBusyState, ICicloVidaPantalla
{
    private CancellationTokenSource _vida = new();
    private readonly Dictionary<long, Func<bool>?> _operaciones = new();
    private readonly object _sincronizacionOperaciones = new();
    private long _siguienteOperacion;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _ocupado;

    public bool IsBusy => Ocupado;

    [ObservableProperty]
    private string _busyMessage = string.Empty;

    /// <summary>Token de vida de la pantalla: se cancela al salir de ella.</summary>
    protected CancellationToken TokenVida => _vida.Token;

    /// <summary>
    /// Idempotente. Si la pantalla se vuelve a mostrar tras desactivarse, renueva el
    /// token de vida para que sus próximas cargas no nazcan canceladas.
    /// </summary>
    public void Activar()
    {
        if (_vida.IsCancellationRequested)
        {
            _vida.Dispose();
            _vida = new CancellationTokenSource();
        }
        AlActivar();
    }

    /// <summary>Las suscripciones de una pantalla se activan de forma idempotente al mostrarse.</summary>
    protected virtual void AlActivar() { }

    /// <summary>Idempotente. Cancela las cargas en curso de la pantalla.</summary>
    public void Desactivar()
    {
        _vida.Cancel();
        AlDesactivar();
    }

    /// <summary>Permite retirar datos de la pantalla sin sustituir su cancelación de vida.</summary>
    protected virtual void AlDesactivar() { }

    /// <summary>Carga inicial vigente; permite confirmar destinos antes de leer un aviso.</summary>
    public Task CargaActual { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Lanza una carga sin esperarla (desde el ctor o un Inicializar) atada a
    /// <see cref="TokenVida"/>. La cancelación por salir de la pantalla se ignora y
    /// cualquier otro error va a <paramref name="alFallar"/>: ninguna tarea queda
    /// con excepciones sin observar.
    /// </summary>
    protected void IniciarCarga(Func<CancellationToken, Task> carga, Action<Exception> alFallar)
    {
        ArgumentNullException.ThrowIfNull(carga);
        ArgumentNullException.ThrowIfNull(alFallar);

        CargaActual = EjecutarCargaAsync(carga, alFallar, TokenVida);
    }

    private static async Task EjecutarCargaAsync(
        Func<CancellationToken, Task> carga, Action<Exception> alFallar, CancellationToken token)
    {
        try
        {
            await carga(token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            // Una carga anterior no debe publicar errores sobre la nueva pantalla.
            if (!token.IsCancellationRequested) alFallar(ex);
        }
    }

    /// <summary>
    /// Ejecuta una operación de pantalla con estado ocupado: activa <see cref="Ocupado"/>,
    /// opcionalmente muestra <paramref name="mensaje"/>, traga la cancelación cooperativa
    /// (salvo <paramref name="tragarCancelacion"/> en false, que la deriva a
    /// <paramref name="alFallar"/> como antes; la cancelación por salir de la pantalla
    /// siempre se traga) y deriva cualquier otro error a <paramref name="alFallar"/>
    /// (normalmente <c>NavigationStore.MostrarErrorInesperado</c>, que registra y no expone
    /// el texto técnico). Al terminar, mantiene <see cref="Ocupado"/> mientras
    /// quede alguna operación vigente de la pantalla.
    /// Punto único del try/catch/finally que antes se copiaba en cada ViewModel.
    /// </summary>
    protected async Task EjecutarOperacionAsync(
        Func<Task> operacion,
        Action<Exception> alFallar,
        string? mensaje = null,
        bool tragarCancelacion = true,
        Func<bool>? sigueVigente = null)
    {
        ArgumentNullException.ThrowIfNull(operacion);
        ArgumentNullException.ThrowIfNull(alFallar);
        // La pantalla puede reactivarse antes de que termine una operación anterior.
        // Su cancelación pertenece a la vida con la que comenzó, no a la nueva.
        var tokenVida = TokenVida;

        if (mensaje is not null)
        {
            BusyMessage = mensaje;
        }

        long identificador;
        lock (_sincronizacionOperaciones)
        {
            identificador = ++_siguienteOperacion;
            _operaciones.Add(identificador, sigueVigente);
            ActualizarOcupado();
        }
        try
        {
            await operacion();
        }
        catch (OperationCanceledException) when (tragarCancelacion || tokenVida.IsCancellationRequested) { }
        catch (Exception ex)
        {
            alFallar(ex);
        }
        finally
        {
            lock (_sincronizacionOperaciones)
            {
                _operaciones.Remove(identificador);
                ActualizarOcupado();
            }
        }
    }

    /// <summary>Recalcula el estado ocupado tras invalidar una operación reemplazable.</summary>
    protected void FinalizarOperacionCancelada()
    {
        lock (_sincronizacionOperaciones)
        {
            ActualizarOcupado();
        }
    }

    private void ActualizarOcupado() => Ocupado = _operaciones.Values.Any(vigente => vigente is null || vigente());
}
