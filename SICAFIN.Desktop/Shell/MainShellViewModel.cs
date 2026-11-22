using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Reflection;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Material.Icons;
using MediatR;
using Microsoft.Extensions.Configuration;
using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Navigation.Models;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Navigation.ViewModels;
using SICAFIN.Desktop.Presentation.Validation;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.Shell;

/// <summary>
/// Shell de sesión. Ctor primario de DI (sin Service Locator, sin factory):
/// NavigationStore + IMediator + SesionActual + IViewModelFactory (scope activo).
/// Se registra Scoped en SessionScope; RootNavigator es dueño del dispose.
/// El ruteo vive en ShellNavigator; este tipo conserva el cromo (módulo
/// activo, notificaciones, sidebar, dispose). Ver MainShellViewModel.Rutas.cs
/// (módulo) y MainShellViewModel.Notificaciones.cs (buzón).
/// </summary>
public sealed partial class MainShellViewModel : ObservableViewModel, IDisposable
{
    public IServicioAtajosTeclado? AtajosTeclado { get; }
    private readonly NavigationStore navigationStore;
    private readonly IMediator _mediator;
    private readonly SesionActual _sesion;
    private readonly ShellNavigator _navigator;
    private readonly IServicioApariencia? _apariencia;
    private object? _parametroNavegacion;
    private readonly string _userName;
    private readonly string _userRole;
    private bool _disposed;
    private readonly CancellationTokenSource _vidaSesion = new();
    private readonly IValidacionSesionActual? _validacionSesion;

    public MainShellViewModel(
        NavigationStore navigationStore,
        IMediator mediator,
        SesionActual sesion,
        IViewModelFactory viewModelFactory,
        IFechaOperativa fecha,
        IServicioApariencia? apariencia = null,
        IServicioAtajosTeclado? atajosTeclado = null,
        GuideProgressService? guideProgress = null,
        IConfiguration? configuration = null,
        IValidacionSesionActual? validacionSesion = null)
    {
        this.navigationStore = navigationStore ?? throw new ArgumentNullException(nameof(navigationStore));
        _mediator = mediator ?? throw new ArgumentNullException(nameof(mediator));
        _sesion = sesion ?? throw new ArgumentNullException(nameof(sesion));
        _validacionSesion = validacionSesion;
        _sesion.Revocada += AlRevocarSesion;
        _apariencia = apariencia;
        AtajosTeclado = atajosTeclado;
        GuideProgress = guideProgress ?? new GuideProgressService(sesion.Id);
        ArgumentNullException.ThrowIfNull(viewModelFactory);
        ArgumentNullException.ThrowIfNull(fecha);

        _userName = sesion.Sesion?.Nombres ?? string.Empty;
        _userRole = sesion.Rol;
        SidebarViewModel = new SidebarViewModel(
            _userName, _userRole, PuedeNavegarA);
        SidebarViewModel.ItemSelected += OnSidebarItemSelected;
        SidebarViewModel.LogoutRequested += Logout;
        SidebarViewModel.PropertyChanged += OnSidebarPropertyChanged;
        navigationStore.NavegacionSolicitada += OnNavegacionSolicitada;
        navigationStore.CierreSesionSolicitado += Logout;

        ModuleName = "SICAFIN";

        _navigator = new ShellNavigator(
            navigationStore, SidebarViewModel, viewModelFactory, _userName, _userRole, sesion.Tiene);

        if (_navigator.NavegarA(Rutas.Inicio, null, out _)) _rutaGuia = Rutas.Inicio;

        SystemVersionDisplay = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0";

        _ = CargarNotificacionesAsync(_vidaSesion.Token);
        IniciarActualizacionAvisos();

        navigationStore.PropertyChanged += OnNavigationStorePropertyChanged;
        IniciarControlInactividad(configuration);
    }

    private void OnSidebarPropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(SidebarViewModel.IsCollapsed))
        {
            OnPropertyChanged(nameof(SidebarCollapsed));
            OnPropertyChanged(nameof(SidebarToggleKind));
        }
    }

    private void OnNavigationStorePropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName is nameof(NavigationStore.IsModalOpen) or nameof(NavigationStore.IsBusy) or nameof(NavigationStore.HayNotificacionAbierta))
        {
            OnPropertyChanged(nameof(MostrarAvisoNuevo));
            OnPropertyChanged(nameof(MostrarSugerenciaGuia));
        }
        if (args.PropertyName == nameof(NavigationStore.CurrentViewModel))
        {
            OnPropertyChanged(nameof(CurrentViewModel));
            OnPropertyChanged(nameof(MostrarAvisoNuevo));
            OnPropertyChanged(nameof(RutaGuiaActual));
            OnPropertyChanged(nameof(MostrarSugerenciaGuia));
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
        else if (args.PropertyName == nameof(NavigationStore.HayNotificacionAbierta))
        {
            OnPropertyChanged(nameof(HayNotificacionAbierta));
            OnPropertyChanged(nameof(EsNotificacionExitosa));
        }
        else if (args.PropertyName == nameof(NavigationStore.EsNotificacionExitosa)
                 || args.PropertyName == nameof(NavigationStore.TipoNotificacionActual))
        {
            OnPropertyChanged(nameof(EsNotificacionExitosa));
            OnPropertyChanged(nameof(TipoNotificacionActual));
            OnPropertyChanged(nameof(IconoNotificacion));
        }
        else if (args.PropertyName == nameof(NavigationStore.TituloNotificacion))
        {
            OnPropertyChanged(nameof(TituloNotificacion));
        }
        else if (args.PropertyName == nameof(NavigationStore.MensajeNotificacion))
        {
            OnPropertyChanged(nameof(MensajeNotificacion));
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
        DetenerActualizacionAvisos();
        DetenerControlInactividad();
        _sesion.Revocada -= AlRevocarSesion;

        _vidaSesion.Cancel();
        _vidaSesion.Dispose();

        navigationStore.NavegacionSolicitada -= OnNavegacionSolicitada;
        navigationStore.CierreSesionSolicitado -= Logout;
        navigationStore.PropertyChanged -= OnNavigationStorePropertyChanged;
        SidebarViewModel.ItemSelected -= OnSidebarItemSelected;
        SidebarViewModel.LogoutRequested -= Logout;
        SidebarViewModel.PropertyChanged -= OnSidebarPropertyChanged;
        LogoutRequested = null;
    }

    public ObservableViewModel? CurrentViewModel => navigationStore.CurrentViewModel;
    public ObservableViewModel? CurrentModalViewModel => navigationStore.CurrentModalViewModel;
    public bool IsModalOpen => navigationStore.IsModalOpen;
    public bool IsBusy => navigationStore.IsBusy;
    public bool HayNotificacionAbierta => navigationStore.HayNotificacionAbierta;
    public bool EsNotificacionExitosa => navigationStore.EsNotificacionExitosa;
    public TipoNotificacion TipoNotificacionActual => navigationStore.TipoNotificacionActual;
    public MaterialIconKind IconoNotificacion => navigationStore.IconoNotificacion;
    public string BusyMessage => navigationStore.BusyMessage;
    public string TituloNotificacion => navigationStore.TituloNotificacion;
    public string MensajeNotificacion => navigationStore.MensajeNotificacion;

    public void RefreshThemeColors() => OnPropertyChanged(nameof(TipoNotificacionActual));

    public SidebarViewModel SidebarViewModel { get; }
    public string ModuleName { get; }

    public bool SidebarCollapsed => SidebarViewModel.IsCollapsed;

    /// <summary>
    /// Icono del botón que contrae/expande el sidebar (estilo toolbar Mifos):
    /// hamburguesa para reabrir cuando está colapsado, chevron para contraer
    /// cuando está expandido.
    /// </summary>
    public MaterialIconKind SidebarToggleKind =>
        SidebarViewModel.IsCollapsed ? MaterialIconKind.Menu : MaterialIconKind.ChevronLeft;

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
        if (SesionBloqueada || !_sesion.Autenticado) return;
        if (_navigator.NavegarA(routeKey, _parametroNavegacion, out string? modulo))
        {
            ModuloActual = modulo;
            _rutaGuia = routeKey;
            OnPropertyChanged(nameof(RutaGuiaActual));
            OnPropertyChanged(nameof(MostrarSugerenciaGuia));
        }
    }

    [RelayCommand]
    private void AbrirTeclado() => navigationStore.ShowModal(
        new ViewModels.Dialogs.AtajosTecladoDialogViewModel(navigationStore, AtajosTeclado ?? new ServicioAtajosTeclado()));

    public bool ExecuteShortcut(string action)
    {
        if (_disposed || SesionBloqueada || IsModalOpen || IsBusy) return false;
        switch (action)
        {
            case "Search": AbrirBusquedaCommand.Execute(null); return true;
            case "Help": AbrirTecladoCommand.Execute(null); return true;
            case "Socios": return EjecutarAtajoRuta(Rutas.Socios);
            case "Caja": return EjecutarAtajoRuta(Rutas.TurnoCaja);
            case "Cobro": return EjecutarAtajoRuta(Rutas.CobroCredito);
            default: return false;
        }
    }
    private bool EjecutarAtajoRuta(string ruta)
    {
        if (!PuedeNavegarA(ruta)) return false;
        NavigateToCommand.Execute(ruta);
        return true;
    }

    [RelayCommand]
    private void AbrirApariencia() => navigationStore.ShowModal(
        new ViewModels.Dialogs.AparienciaDialogViewModel(navigationStore, _apariencia ?? new ServicioApariencia()));

    [RelayCommand]
    private void Logout()
    {
        LimpiarCredencialesBloqueo();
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
        navigationStore.ShowModal(new ViewModels.Dialogs.BusquedaGlobalViewModel(_mediator, navigationStore, _sesion));
    }

    [RelayCommand]
    private void CloseModal()
    {
        navigationStore.CloseModal();
    }
}
