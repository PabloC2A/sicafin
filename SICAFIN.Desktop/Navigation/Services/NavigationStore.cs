using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using SICAFIN.Desktop.Navigation;
using CommunityToolkit.Mvvm.ComponentModel;
using System.ComponentModel;
using System.Windows.Input;
using SICAFIN.Desktop.ViewModels.Dialogs;

namespace SICAFIN.Desktop.Navigation.Services;

public sealed partial class NavigationStore : ObservableObject
{
    public const string UnexpectedErrorMessage =
        "No se pudo completar la operación. Verifique los datos e intente nuevamente.";

    private static readonly TimeSpan NotificationAutoCloseDelay = TimeSpan.FromSeconds(5);

    private ViewModelBase? currentViewModel;
    private string notificationTitle = string.Empty;
    private string notificationMessage = string.Empty;
    private CancellationTokenSource? notificationAutoCloseCts;

    public ViewModelBase? CurrentViewModel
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

    public void SetCurrentViewModel(ViewModelBase? viewModel)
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

    private ViewModelBase? currentModalViewModel;

    public ViewModelBase? CurrentModalViewModel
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

    public void ShowModal(ViewModelBase modalViewModel)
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

    private bool isSuccessNotification;
    public bool IsSuccessNotification => isSuccessNotification;

    public void ShowSuccess(string message, string title = "Operación exitosa")
    {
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
                Dispatcher.UIThread.Post(ClearNotification);
            }
        }
        catch (TaskCanceledException)
        {
        }
    }
}
