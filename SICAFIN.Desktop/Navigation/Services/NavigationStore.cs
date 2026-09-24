using System;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using SICAFIN.Desktop.Navigation;
using System.Windows.Input;
using SICAFIN.Desktop.ViewModels.Dialogs;

namespace SICAFIN.Desktop.Navigation.Services;

public sealed partial class NavigationStore : ObservableObject, IDisposable
{
    public const string UnexpectedErrorMessage =
        "No se pudo completar la operación. Verifique los datos e intente nuevamente.";

    private static readonly TimeSpan NotificationAutoCloseDelay = TimeSpan.FromSeconds(5);

    private ObservableViewModel? currentViewModel;
    private string notificationTitle = string.Empty;
    private string notificationMessage = string.Empty;
    private CancellationTokenSource? notificationAutoCloseCts;
    private ObservableViewModel? currentModalViewModel;
    private bool isSuccessNotification;
    private bool disposed;

    public ObservableViewModel? CurrentViewModel
    {
        get => currentViewModel;
        set
        {
            if (ReferenceEquals(currentViewModel, value)) return;

            if (currentViewModel is INotifyPropertyChanged previous)
                previous.PropertyChanged -= OnCurrentViewModelPropertyChanged;

            SetProperty(ref currentViewModel, value);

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
            if (SetProperty(ref currentModalViewModel, value))
            {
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

    public bool IsSuccessNotification => isSuccessNotification;

    public void ShowModal(ObservableViewModel modalViewModel)
    {
        CurrentModalViewModel = modalViewModel;
    }

    public void ShowConfirmation(
        string title,
        string message,
        string confirmText,
        ICommand confirmCommand,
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

    public void CloseModal()
    {
        CurrentModalViewModel = null;
    }

    public void ShowSuccess(string message, string title = "Operación exitosa")
    {
        ThrowIfDisposed();
        notificationAutoCloseCts?.Cancel();
        SetProperty(ref isSuccessNotification, true, nameof(IsSuccessNotification));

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

    public void ShowError(string message = UnexpectedErrorMessage, string title = "No se pudo completar")
    {
        ThrowIfDisposed();
        notificationAutoCloseCts?.Cancel();
        SetProperty(ref isSuccessNotification, false, nameof(IsSuccessNotification));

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

    public void ClearNotification()
    {
        notificationAutoCloseCts?.Cancel();
        notificationAutoCloseCts = null;
        SetProperty(ref isSuccessNotification, false, nameof(IsSuccessNotification));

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
