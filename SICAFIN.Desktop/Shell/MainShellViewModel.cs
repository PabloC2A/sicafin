using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Reflection;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Navigation.ViewModels;
using SICAFIN.Desktop.Services;
using ViewModelBase = SICAFIN.Desktop.Navigation.ViewModelBase;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Material.Icons;
using MediatR;

namespace SICAFIN.Desktop.Shell;

/// <summary>
/// Shell de sesión. Ctor primario de DI (sin Service Locator, sin factory):
/// NavigationStore + IMediator + SesionActual + IViewModelFactory (scope activo).
/// Se registra Scoped en SessionScope; RootNavigator es dueño del dispose.
/// El ruteo vive en ShellNavigator; este tipo conserva el cromo (módulo
/// activo, notificaciones, sidebar, dispose). Ver MainShellViewModel.Rutas.cs
/// (módulo) y MainShellViewModel.Notificaciones.cs (buzón).
/// </summary>
public sealed partial class MainShellViewModel : ViewModelBase, IDisposable
{
    private readonly NavigationStore navigationStore;
    private readonly IMediator _mediator;
    private readonly SesionActual _sesion;
    private readonly ShellNavigator _navigator;
    private object? _parametroNavegacion;
    private readonly string _userName;
    private readonly string _userRole;
    private bool _disposed;

    public MainShellViewModel(
        NavigationStore navigationStore,
        IMediator mediator,
        SesionActual sesion,
        IViewModelFactory viewModelFactory)
    {
        this.navigationStore = navigationStore ?? throw new ArgumentNullException(nameof(navigationStore));
        _mediator = mediator ?? throw new ArgumentNullException(nameof(mediator));
        _sesion = sesion ?? throw new ArgumentNullException(nameof(sesion));
        ArgumentNullException.ThrowIfNull(viewModelFactory);

        _userName = sesion.Sesion?.Nombres ?? string.Empty;
        _userRole = sesion.Sesion?.Rol ?? "Administrador";
        SidebarViewModel = new SidebarViewModel(_userName, _userRole);
        SidebarViewModel.ItemSelected += OnSidebarItemSelected;
        SidebarViewModel.LogoutRequested += Logout;
        SidebarViewModel.PropertyChanged += OnSidebarPropertyChanged;
        navigationStore.NavegacionSolicitada += OnNavegacionSolicitada;

        ModuleName = "SICAFIN";

        _navigator = new ShellNavigator(
            navigationStore, SidebarViewModel, viewModelFactory, _userName, _userRole);

        _navigator.NavegarA("Dashboard", null, out _);

        var culture = new System.Globalization.CultureInfo("es-ES");
        CurrentDateTimeDisplay = DateTime.Now.ToString("dd 'de' MMMM, yyyy", culture);
        var month = DateTime.Now.ToString("MMMM", culture);
        CurrentDateTimeDisplay = CurrentDateTimeDisplay.Replace(month, char.ToUpperInvariant(month[0]) + month.Substring(1), StringComparison.Ordinal);

        SystemVersionDisplay = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0";

        _ = CargarNotificacionesAsync();

        navigationStore.PropertyChanged += OnNavigationStorePropertyChanged;
    }

    private void OnSidebarPropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(SidebarViewModel.IsCollapsed))
        {
            OnPropertyChanged(nameof(SidebarCollapsed));
            OnPropertyChanged(nameof(SidebarChevronKind));
        }
    }

    private void OnNavigationStorePropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(NavigationStore.CurrentViewModel))
        {
            OnPropertyChanged(nameof(CurrentViewModel));
        }
        else if (args.PropertyName == nameof(NavigationStore.CurrentModalViewModel))
        {
            OnPropertyChanged(nameof(CurrentModalViewModel));
        }
        else if (args.PropertyName == nameof(NavigationStore.IsModalOpen))
        {
            OnPropertyChanged(nameof(IsModalOpen));
        }
        else if (args.PropertyName == nameof(NavigationStore.IsBusy))
        {
            OnPropertyChanged(nameof(IsBusy));
        }
        else if (args.PropertyName == nameof(NavigationStore.BusyMessage))
        {
            OnPropertyChanged(nameof(BusyMessage));
        }
        else if (args.PropertyName == nameof(NavigationStore.IsNotificationOpen))
        {
            OnPropertyChanged(nameof(IsNotificationOpen));
            OnPropertyChanged(nameof(IsSuccessNotification));
        }
        else if (args.PropertyName == nameof(NavigationStore.IsSuccessNotification))
        {
            OnPropertyChanged(nameof(IsSuccessNotification));
        }
        else if (args.PropertyName == nameof(NavigationStore.NotificationTitle))
        {
            OnPropertyChanged(nameof(NotificationTitle));
        }
        else if (args.PropertyName == nameof(NavigationStore.NotificationMessage))
        {
            OnPropertyChanged(nameof(NotificationMessage));
        }
    }

    /// <summary>
    /// Desuscripción de eventos de sesión (evita fuga de handlers entre logins).
    /// Idempotente; lo invoca RootNavigator.Dispose / Logout.
    /// </summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        navigationStore.NavegacionSolicitada -= OnNavegacionSolicitada;
        navigationStore.PropertyChanged -= OnNavigationStorePropertyChanged;
        SidebarViewModel.ItemSelected -= OnSidebarItemSelected;
        SidebarViewModel.LogoutRequested -= Logout;
        SidebarViewModel.PropertyChanged -= OnSidebarPropertyChanged;
        LogoutRequested = null;
    }

    public ViewModelBase? CurrentViewModel => navigationStore.CurrentViewModel;
    public ViewModelBase? CurrentModalViewModel => navigationStore.CurrentModalViewModel;
    public bool IsModalOpen => navigationStore.IsModalOpen;
    public bool IsBusy => navigationStore.IsBusy;
    public bool IsNotificationOpen => navigationStore.IsNotificationOpen;
    public bool IsSuccessNotification => navigationStore.IsSuccessNotification;
    public string BusyMessage => navigationStore.BusyMessage;
    public string NotificationTitle => navigationStore.NotificationTitle;
    public string NotificationMessage => navigationStore.NotificationMessage;

    public SidebarViewModel SidebarViewModel { get; }
    public string ModuleName { get; }

    public bool SidebarCollapsed => SidebarViewModel.IsCollapsed;

    public MaterialIconKind SidebarChevronKind =>
        SidebarViewModel.IsCollapsed ? MaterialIconKind.ChevronRight : MaterialIconKind.ChevronLeft;

    [ObservableProperty]
    private string currentDateTimeDisplay = string.Empty;

    [ObservableProperty]
    private string systemVersionDisplay = string.Empty;

    public event Action? LogoutRequested;

    private void OnSidebarItemSelected(string routeKey)
    {
        NavegarA(routeKey);
    }

    private void OnNavegacionSolicitada(string routeKey, object? parametro)
    {
        _parametroNavegacion = parametro;
        try
        {
            NavegarA(routeKey);
        }
        finally
        {
            _parametroNavegacion = null;
        }
    }

    private void NavegarA(string routeKey)
    {
        if (_navigator.NavegarA(routeKey, _parametroNavegacion, out string? modulo))
        {
            ModuloActual = modulo;
        }
    }

    [RelayCommand]
    private void Logout()
    {
        LogoutRequested?.Invoke();
    }

    [RelayCommand]
    private void ToggleSidebar()
    {
        SidebarViewModel.IsCollapsed = !SidebarViewModel.IsCollapsed;
    }

    [RelayCommand]
    private void NavigateTo(string routeKey)
    {
        NavegarA(routeKey);
    }

    [RelayCommand]
    private void AbrirBusqueda()
    {
        navigationStore.ShowModal(new ViewModels.Dialogs.GlobalSearchViewModel(_mediator, navigationStore));
    }

    [RelayCommand]
    private void CloseModal()
    {
        navigationStore.CloseModal();
    }
}
