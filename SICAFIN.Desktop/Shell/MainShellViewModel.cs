using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Reflection;
using System.Threading;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Navigation.ViewModels;
using ViewModelBase = SICAFIN.Desktop.Navigation.ViewModelBase;
using SeguridadViewModel = SICAFIN.Desktop.ViewModels.Seguridad.SeguridadViewModel;
using AhorrosViewModel = SICAFIN.Desktop.ViewModels.Captaciones.AhorrosViewModel;
using AportesViewModel = SICAFIN.Desktop.ViewModels.Captaciones.AportesViewModel;
using CreditosViewModel = SICAFIN.Desktop.ViewModels.Creditos.CreditosViewModel;
using ProductosViewModel = SICAFIN.Desktop.ViewModels.Configuracion.Productos.ProductosViewModel;
using CajaTurnoViewModel = SICAFIN.Desktop.ViewModels.Ventanilla.CajaTurnoViewModel;
using ConfiguracionCajasViewModel = SICAFIN.Desktop.ViewModels.Configuracion.Cajas.ConfiguracionCajasViewModel;
using ConfiguracionCatalogosViewModel = SICAFIN.Desktop.ViewModels.Configuracion.Catalogos.ConfiguracionCatalogosViewModel;
using SICAFIN.Desktop.ViewModels.Navigation;
using SICAFIN.Desktop.ViewModels.Socios;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Material.Icons;

namespace SICAFIN.Desktop.Shell;

public partial class MainShellViewModel : ViewModelBase
{
    private readonly NavigationStore navigationStore;
    /// <summary>
    /// Registro de rutas: cada routeKey se asocia a una fábrica de ViewModel.
    /// Agregar nuevas rutas aquí conforme se migran las pantallas.
    /// </summary>
    private readonly Dictionary<string, Func<ViewModelBase>> _routeFactories;
    private object? _parametroNavegacion;

    public MainShellViewModel(NavigationStore navigationStore, string userName, string userRole = "Administrador")
    {
        this.navigationStore = navigationStore;
        SidebarViewModel = new SidebarViewModel(userName, userRole);
        SidebarViewModel.ItemSelected += OnSidebarItemSelected;
        SidebarViewModel.LogoutRequested += Logout;
        SidebarViewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(SidebarViewModel.IsCollapsed))
            {
                OnPropertyChanged(nameof(SidebarCollapsed));
                OnPropertyChanged(nameof(SidebarChevronKind));
            }
        };
        navigationStore.NavegacionSolicitada += OnNavegacionSolicitada;

        ModuleName = "SICAFIN";

        _routeFactories = new Dictionary<string, Func<ViewModelBase>>();

        // Dashboard inicial por defecto
        _routeFactories["Dashboard"] = () => new SimpleModuleDashboardViewModel(
            ModuleName,
            "Bienvenido al sistema SICAFIN. Seleccione una opción disponible del menú lateral para continuar.");

        // Socios (migrado a componentes)
        _routeFactories["Socios"] = CrearSociosListViewModel;
        _routeFactories["RegistrarSocio"] = CrearSocioRegistroViewModel;
        _routeFactories["FichaSocio"] = CrearSocioFichaViewModel;
        _routeFactories["EditarSocio"] = CrearSocioEditarViewModel;
        // Aliases de rutas anteriores
        _routeFactories["Clientes"] = CrearSociosListViewModel;
        _routeFactories["PadronClientes"] = CrearSociosListViewModel;
        _routeFactories["RegistrarCliente"] = CrearSocioRegistroViewModel;
        _routeFactories["ActualizarCliente"] = CrearSocioFichaViewModel;
        _routeFactories["FichaCliente"] = CrearSocioFichaViewModel;

        // Rutas del Módulo Financiero / Ahorros
        _routeFactories["Ahorros"] = () => ObtenerAhorrosViewModel(0);
        _routeFactories["AperturaAhorro"] = () => ObtenerAhorrosViewModel(1);
        _routeFactories["DepositoAhorro"] = () => ObtenerAhorrosViewModel(2);
        _routeFactories["RetiroAhorro"] = () => ObtenerAhorrosViewModel(3);
        _routeFactories["MantenimientoAhorro"] = () => ObtenerAhorrosViewModel(4);
        _routeFactories["LiquidacionAhorro"] = () => ObtenerAhorrosViewModel(4);

        // Rutas del Módulo Financiero / Aportaciones
        _routeFactories["Aportes"] = () => ObtenerAportesViewModel(0);
        _routeFactories["AperturaAporte"] = () => ObtenerAportesViewModel(1);
        _routeFactories["CompraCertificados"] = () => ObtenerAportesViewModel(2);
        _routeFactories["CierreAporte"] = () => ObtenerAportesViewModel(3);
        _routeFactories["LiquidacionAporte"] = () => ObtenerAportesViewModel(3);
        _routeFactories["ExcedentesAporte"] = () => ObtenerAportesViewModel(4);

        // Rutas del Módulo Financiero / Préstamos y Créditos
        _routeFactories["Creditos"] = () => ObtenerCreditosViewModel(0);
        _routeFactories["Prestamos"] = () => ObtenerCreditosViewModel(0);
        _routeFactories["SolicitudCredito"] = () => ObtenerCreditosViewModel(1);
        _routeFactories["NuevoCredito"] = () => ObtenerCreditosViewModel(1);
        _routeFactories["CobroCredito"] = () => ObtenerCreditosViewModel(2);
        _routeFactories["AprobacionCredito"] = () => ObtenerCreditosViewModel(3);
        _routeFactories["CarteraCredito"] = () => ObtenerCreditosViewModel(4);
        _routeFactories["Restructuracion"] = () => ObtenerCreditosViewModel(4);
        _routeFactories["CobranzaRecuperacion"] = () => ObtenerCreditosViewModel(4);

        // Rutas del Módulo de Configuración / Seguridad
        _routeFactories["Seguridad"] = () => ObtenerSeguridadViewModel(0);
        _routeFactories["UsuariosSistema"] = () => ObtenerSeguridadViewModel(0);
        _routeFactories["RolesPermisos"] = () => ObtenerSeguridadViewModel(1);
        _routeFactories["CambiarClave"] = () => ObtenerSeguridadViewModel(2);

        // Rutas del Módulo de Configuración / Catálogo de Productos
        _routeFactories["Productos"] = () => ObtenerProductosViewModel(0);
        _routeFactories["ProductosCredito"] = () => ObtenerProductosViewModel(0);
        _routeFactories["ProductosAhorro"] = () => ObtenerProductosViewModel(1);
        _routeFactories["ProductosAporte"] = () => ObtenerProductosViewModel(2);

        // Rutas del Módulo Financiero / Ventanilla — Turno de Caja
        _routeFactories["TurnoCaja"] = () => ObtenerCajaTurnoViewModel(0);
        _routeFactories["ArqueoCaja"] = () => ObtenerCajaTurnoViewModel(2);
        _routeFactories["HistorialTurnos"] = () => ObtenerCajaTurnoViewModel(3);

        // Rutas del Módulo de Configuración / Terminales de Caja
        _routeFactories["TerminalesCaja"] = () => ObtenerConfigCajasViewModel();

        // Rutas del Módulo de Configuración / Catálogos del Sistema
        _routeFactories["CatalogosMediosPago"] = () => ObtenerConfigCatalogosViewModel(0);
        _routeFactories["CatalogosCalendario"] = () => ObtenerConfigCatalogosViewModel(1);
        _routeFactories["CatalogosRiesgo"] = () => ObtenerConfigCatalogosViewModel(2);
        _routeFactories["CatalogosProcesos"] = () => ObtenerConfigCatalogosViewModel(3);

        navigationStore.CurrentViewModel = _routeFactories["Dashboard"]();

        var culture = new System.Globalization.CultureInfo("es-ES");
        CurrentDateTimeDisplay = DateTime.Now.ToString("dd 'de' MMMM, yyyy", culture);
        var month = DateTime.Now.ToString("MMMM", culture);
        CurrentDateTimeDisplay = CurrentDateTimeDisplay.Replace(month, char.ToUpper(month[0]) + month.Substring(1));

        SystemVersionDisplay = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0";

        this.navigationStore.PropertyChanged += (_, args) =>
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
        };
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

    public ObservableCollection<object> Notificaciones { get; } = new();

    [ObservableProperty]
    private int _unreadCount;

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
        NavegarA(routeKey);
        _parametroNavegacion = null;
    }

    private void NavegarA(string routeKey)
    {
        if (_routeFactories.TryGetValue(routeKey, out var factory))
        {
            navigationStore.CurrentViewModel = factory();
            SidebarViewModel.SelectItem(routeKey);
        }
        else
        {
            navigationStore.CurrentViewModel = new SimpleModuleDashboardViewModel(
                routeKey,
                $"Sección '{routeKey}'. La pantalla se conectará con el nuevo backend en la siguiente fase de migración.");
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
    private void CloseModal()
    {
        navigationStore.CloseModal();
    }

    [RelayCommand]
    private void CloseNotification()
    {
        navigationStore.ClearNotification();
    }

    [RelayCommand]
    private void MarkAllRead()
    {
        Notificaciones.Clear();
        UnreadCount = 0;
    }

    private static ViewModelBase ObtenerSeguridadViewModel(int tabIndex)
    {
        var vm = App.Servicios.GetRequiredService<SeguridadViewModel>();
        vm.SelectedTabIndex = tabIndex;
        return vm;
    }

    private ViewModelBase CrearSociosListViewModel()
    {
        var vm = App.Servicios.GetRequiredService<SociosListViewModel>();
        vm.SetNavigationStore(navigationStore);
        return vm;
    }

    private ViewModelBase CrearSocioRegistroViewModel()
    {
        var vm = App.Servicios.GetRequiredService<SocioRegistroViewModel>();
        vm.SetNavigationStore(navigationStore);
        return vm;
    }

    private ViewModelBase CrearSocioFichaViewModel()
    {
        var vm = App.Servicios.GetRequiredService<SocioFichaViewModel>();
        vm.SetNavigationStore(navigationStore);
        if (_parametroNavegacion is Guid clienteId)
        {
            vm.CargarAsync(clienteId, CancellationToken.None);
        }
        return vm;
    }

    private ViewModelBase CrearSocioEditarViewModel()
    {
        var vm = App.Servicios.GetRequiredService<SocioEditarViewModel>();
        vm.SetNavigationStore(navigationStore);
        if (_parametroNavegacion is Guid clienteId)
        {
            vm.CargarAsync(clienteId, CancellationToken.None);
        }
        return vm;
    }

    private ViewModelBase ObtenerAhorrosViewModel(int modo)
    {
        var vm = App.Servicios.GetRequiredService<AhorrosViewModel>();
        vm.SetNavigationStore(navigationStore);
        vm.ActivarModo(modo);
        return vm;
    }

    private ViewModelBase ObtenerCreditosViewModel(int modo)
    {
        var vm = App.Servicios.GetRequiredService<CreditosViewModel>();
        vm.SetNavigationStore(navigationStore);
        vm.ActivarModo(modo);
        return vm;
    }

    private ViewModelBase ObtenerAportesViewModel(int modo)
    {
        var vm = App.Servicios.GetRequiredService<AportesViewModel>();
        vm.SetNavigationStore(navigationStore);
        vm.ActivarModo(modo);
        return vm;
    }

    private ViewModelBase ObtenerProductosViewModel(int tabIndex)
    {
        var vm = App.Servicios.GetRequiredService<ProductosViewModel>();
        vm.SetNavigationStore(navigationStore);
        vm.ActivarTab(tabIndex);
        return vm;
    }

    private ViewModelBase ObtenerCajaTurnoViewModel(int tabIndex)
    {
        var vm = App.Servicios.GetRequiredService<CajaTurnoViewModel>();
        vm.SetNavigationStore(navigationStore);
        vm.ActivarTab(tabIndex);
        return vm;
    }

    private ViewModelBase ObtenerConfigCajasViewModel()
    {
        var vm = App.Servicios.GetRequiredService<ConfiguracionCajasViewModel>();
        vm.SetNavigationStore(navigationStore);
        return vm;
    }

    private ViewModelBase ObtenerConfigCatalogosViewModel(int tabIndex)
    {
        var vm = App.Servicios.GetRequiredService<ConfiguracionCatalogosViewModel>();
        vm.SetNavigationStore(navigationStore);
        vm.ActivarTab(tabIndex);
        return vm;
    }
}
