using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System.Windows.Input;
using System;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using Material.Icons;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging;
using SICAFIN.Desktop.Navigation.Models;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Presentation.Messages;
using SICAFIN.Desktop.Presentation.Validation;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Domain.Common;

namespace SICAFIN.Desktop.Navigation.Services;

/// <summary>
/// Estado de navegación de la sesión: pantalla actual, modal y notificaciones.
/// Además es el punto único de los errores inesperados de presentación
/// (<see cref="MostrarErrorInesperado(Exception)"/>): los registra en el log con una
/// referencia corta y muestra al operador un mensaje amigable, nunca el texto técnico.
/// Gobierna el ciclo de vida (<see cref="ICicloVidaPantalla"/>) de la pantalla y el
/// modal: al salir de ellos se cancelan sus cargas pendientes.
/// </summary>
public sealed partial class NavigationStore : ObservableObject, IDisposable
{
    public const string UnexpectedErrorMessage = ErroresInesperados.MensajeBase;

    private const string TituloErrorPorDefecto = "No se pudo completar";

    private static readonly TimeSpan NotificationAutoCloseDelay = TimeSpan.FromSeconds(5);

    private ObservableViewModel? currentViewModel;
    private string notificationTitle = string.Empty;
    private string notificationMessage = string.Empty;
    private CancellationTokenSource? notificationAutoCloseCts;
    private ObservableViewModel? currentModalViewModel;
    private TipoNotificacion tipoNotificacion = TipoNotificacion.Error;
    private bool disposed;
    private readonly ILogger<NavigationStore> logger;

    public NavigationStore(ILogger<NavigationStore>? logger = null)
    {
        this.logger = logger ?? NullLogger<NavigationStore>.Instance;
    }

    public ObservableViewModel? CurrentViewModel
    {
        get => currentViewModel;
        set
        {
            if (ReferenceEquals(currentViewModel, value)) return;

            if (currentViewModel is INotifyPropertyChanged previous)
                previous.PropertyChanged -= OnCurrentViewModelPropertyChanged;
            (currentViewModel as ICicloVidaPantalla)?.Desactivar();

            SetProperty(ref currentViewModel, value);
            (currentViewModel as ICicloVidaPantalla)?.Activar();

            if (currentViewModel is INotifyPropertyChanged current)
                current.PropertyChanged += OnCurrentViewModelPropertyChanged;

            ShowErrorMessageFrom(currentViewModel);
            NotifyBusyStateChanged();
        }
    }

    public void SetCurrentViewModel(ObservableViewModel? viewModel)
    {
        CurrentViewModel = viewModel;
    }

    /// <summary>
    /// Solicitud de navegación por ruta (el Shell la resuelve).
    /// Permite a cualquier ViewModel navegar sin conocer al Shell.
    /// </summary>
    public event Action<string, object?>? NavegacionSolicitada;

    public void SolicitarNavegacion(string routeKey, object? parametro = null)
    {
        NavegacionSolicitada?.Invoke(routeKey, parametro);
    }

    public ObservableViewModel? CurrentModalViewModel
    {
        get => currentModalViewModel;
        set
        {
            var anterior = currentModalViewModel;
            if (SetProperty(ref currentModalViewModel, value))
            {
                (anterior as ICicloVidaPantalla)?.Desactivar();
                (currentModalViewModel as ICicloVidaPantalla)?.Activar();
                OnPropertyChanged(nameof(IsModalOpen));
            }
        }
    }

    public bool IsModalOpen => CurrentModalViewModel != null;
    public bool IsNotificationOpen => !string.IsNullOrWhiteSpace(NotificationMessage);
    public string NotificationTitle => notificationTitle;
    public string NotificationMessage => notificationMessage;
    public bool IsBusy => CurrentViewModel is IBusyState { IsBusy: true };
    public string BusyMessage => CurrentViewModel is IBusyState state
        ? state.BusyMessage
        : "Procesando...";

    public bool IsSuccessNotification => tipoNotificacion == TipoNotificacion.Exito;

    public TipoNotificacion NotificationKind => tipoNotificacion;

    public MaterialIconKind NotificationIcon => tipoNotificacion switch
    {
        TipoNotificacion.Exito => MaterialIconKind.CheckCircleOutline,
        TipoNotificacion.Error => MaterialIconKind.AlertCircleOutline,
        TipoNotificacion.Informacion => MaterialIconKind.InformationOutline,
        _ => MaterialIconKind.AlertOutline,
    };

    public void ShowModal(ObservableViewModel modalViewModel)
    {
        CurrentModalViewModel = modalViewModel;
    }

    public void ShowConfirmation(
        string title,
        string message,
        string confirmText,
        System.Windows.Input.ICommand confirmCommand,
        bool isDanger = false,
        params (string Label, string Value)[] details)
    {
        ShowModal(new ConfirmationDialogViewModel(
            this,
            title,
            message,
            confirmText,
            confirmCommand,
            details.Select(detail => new ConfirmationDetail(detail.Label, detail.Value)),
            isDanger));
    }

    /// <summary>
    /// Diálogo de desactivación en un solo lugar: fija "Desactivar" + peligro.
    /// Cubre las 12 confirmaciones de desactivación de todos los módulos.
    /// </summary>
    public void ConfirmarDesactivar(
        string title,
        string message,
        System.Windows.Input.ICommand confirmCommand,
        params (string Label, string Value)[] details) =>
        ShowConfirmation(title, message, "Desactivar", confirmCommand, true, details);

    public void CloseModal()
    {
        CurrentModalViewModel = null;
    }

    public void ShowSuccess(string message, string title = "Operación exitosa") =>
        MostrarNotificacion(TipoNotificacion.Exito, message, title);

    public void ShowError(string message = UnexpectedErrorMessage, string title = "No se pudo completar") =>
        MostrarNotificacion(TipoNotificacion.Error, message, title);

    public void ShowInfo(string message, string title = "Para su información") =>
        MostrarNotificacion(TipoNotificacion.Informacion, message, title);

    public void ShowWarning(string message, string title = "Atención") =>
        MostrarNotificacion(TipoNotificacion.Advertencia, message, title);

    private void MostrarNotificacion(TipoNotificacion tipo, string message, string title)
    {
        ThrowIfDisposed();
        notificationAutoCloseCts?.Cancel();
        if (SetProperty(ref tipoNotificacion, tipo, nameof(NotificationKind)))
        {
            OnPropertyChanged(nameof(IsSuccessNotification));
            OnPropertyChanged(nameof(NotificationIcon));
        }

        if (SetProperty(ref notificationTitle, title, nameof(NotificationTitle)))
        {
            OnPropertyChanged(nameof(IsNotificationOpen));
        }

        if (SetProperty(ref notificationMessage, message, nameof(NotificationMessage)))
        {
            OnPropertyChanged(nameof(IsNotificationOpen));
        }

        StartNotificationAutoClose();
    }

    /// <summary>
    /// Notifica los errores de negocio de un <c>Resultado</c> fallido (reglas,
    /// validaciones, no encontrados): son para el operador, no van al log.
    /// </summary>
    public void MostrarErrores(IEnumerable<DomainError> errores, string title = TituloErrorPorDefecto)
        => ShowError(MensajesError.Unir(errores), title);

    /// <summary>
    /// Registra un error inesperado (bug o fallo técnico, no una regla de negocio:
    /// esas llegan como Resultado fallido) y devuelve el mensaje para el operador,
    /// con una referencia corta que permite ubicar el detalle en el log.
    /// </summary>
    public string RegistrarErrorInesperado(Exception ex, string? contexto = null)
        => ErroresInesperados.Registrar(logger, ex, contexto);

    /// <summary>Registra el error inesperado y lo notifica al operador.</summary>
    public void MostrarErrorInesperado(Exception ex) => MostrarErrorInesperado(ex, null);

    /// <inheritdoc cref="MostrarErrorInesperado(Exception)"/>
    public void MostrarErrorInesperado(Exception ex, string? contexto)
    {
        var mensaje = RegistrarErrorInesperado(ex, contexto);
        if (!disposed)
        {
            ShowError(mensaje, contexto ?? TituloErrorPorDefecto);
        }
    }

    public void ClearNotification()
    {
        notificationAutoCloseCts?.Cancel();
        notificationAutoCloseCts = null;
        if (SetProperty(ref tipoNotificacion, TipoNotificacion.Error, nameof(NotificationKind)))
        {
            OnPropertyChanged(nameof(IsSuccessNotification));
            OnPropertyChanged(nameof(NotificationIcon));
        }

        if (SetProperty(ref notificationTitle, string.Empty, nameof(NotificationTitle)))
        {
            OnPropertyChanged(nameof(IsNotificationOpen));
        }

        if (SetProperty(ref notificationMessage, string.Empty, nameof(NotificationMessage)))
        {
            OnPropertyChanged(nameof(IsNotificationOpen));
        }
    }

    /// <summary>
    /// Limpieza de sesión: VM actual, modal y notificación (logout / cierre de ventana).
    /// </summary>
    public void Clear()
    {
        SetCurrentViewModel(null);
        CloseModal();
        ClearNotification();
    }

    private void OnCurrentViewModelPropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName is nameof(IBusyState.IsBusy) or nameof(IBusyState.BusyMessage))
            NotifyBusyStateChanged();

        if (args.PropertyName == "ErrorMessage")
            ShowErrorMessageFrom(sender);
    }

    private void NotifyBusyStateChanged()
    {
        OnPropertyChanged(nameof(IsBusy));
        OnPropertyChanged(nameof(BusyMessage));
    }

    private void ShowErrorMessageFrom(object? source)
    {
        if (source is null) return;

        var message = source.GetType().GetProperty("ErrorMessage")?.GetValue(source) as string;
        if (!string.IsNullOrWhiteSpace(message))
        {
            ShowError(message);
        }
    }

    private void StartNotificationAutoClose()
    {
        var cts = new CancellationTokenSource();
        notificationAutoCloseCts = cts;
        _ = AutoCloseNotificationAsync(cts.Token);
    }

    private async Task AutoCloseNotificationAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(NotificationAutoCloseDelay, cancellationToken);
            if (!cancellationToken.IsCancellationRequested)
            {
                await Dispatcher.UIThread.InvokeAsync(ClearNotification);
            }
        }
        catch (TaskCanceledException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
    }

    /// <summary>
    /// Dueño del ciclo de vida del store (scoped por sesión).
    /// Cancela el CTS de auto-close y limpia VM/modal/notificación.
    /// </summary>
    public void Dispose()
    {
        if (disposed) return;
        disposed = true;

        notificationAutoCloseCts?.Cancel();
        notificationAutoCloseCts?.Dispose();
        notificationAutoCloseCts = null;

        Clear();
        NavegacionSolicitada = null;
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
    }
}
