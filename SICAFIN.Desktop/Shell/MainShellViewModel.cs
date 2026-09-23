using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Reflection;
using System.Threading;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Navigation.ViewModels;
using SICAFIN.Desktop.Services;
using ViewModelBase = SICAFIN.Desktop.Navigation.ViewModelBase;
using ProductosViewModel = SICAFIN.Desktop.ViewModels.Configuracion.Productos.ProductosViewModel;
using ConfiguracionCajasViewModel = SICAFIN.Desktop.ViewModels.Configuracion.Cajas.ConfiguracionCajasViewModel;
using ConfiguracionCatalogosViewModel = SICAFIN.Desktop.ViewModels.Configuracion.Catalogos.ConfiguracionCatalogosViewModel;
using SICAFIN.Desktop.ViewModels.Navigation;
using SICAFIN.Desktop.ViewModels.Socios;
using SICAFIN.Desktop.ViewModels.Personal;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Material.Icons;
using MediatR;

namespace SICAFIN.Desktop.Shell;

/// <summary>
/// Shell de sesión. Ctor primario de DI (sin Service Locator, sin factory):
/// NavigationStore + IMediator + SesionActual + IViewModelFactory (scope activo).
/// Se registra Scoped en SessionScope; RootNavigator es dueño del dispose.
/// </summary>
public sealed partial class MainShellViewModel : ViewModelBase, IDisposable
{
    private readonly NavigationStore navigationStore;
    private readonly IMediator _mediator;
    private readonly SesionActual _sesion;
    private readonly IViewModelFactory _viewModelFactory;
    /// <summary>
    /// Registro de rutas: cada routeKey se asocia a una fábrica de ViewModel.
    /// Agregar nuevas rutas aquí conforme se migran las pantallas.
    /// </summary>
    private readonly Dictionary<string, Func<ViewModelBase>> _routeFactories;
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
        _viewModelFactory = viewModelFactory ?? throw new ArgumentNullException(nameof(viewModelFactory));

        _userName = sesion.Sesion?.Nombres ?? string.Empty;
        _userRole = sesion.Sesion?.Rol ?? "Administrador";
        SidebarViewModel = new SidebarViewModel(_userName, _userRole);
        SidebarViewModel.ItemSelected += OnSidebarItemSelected;
        SidebarViewModel.LogoutRequested += Logout;
        SidebarViewModel.PropertyChanged += OnSidebarPropertyChanged;
        navigationStore.NavegacionSolicitada += OnNavegacionSolicitada;

        ModuleName = "SICAFIN";

        _routeFactories = new Dictionary<string, Func<ViewModelBase>>();

        // Dashboard inicial por defecto
        _routeFactories["Dashboard"] = CrearHomeViewModel;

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

        // Rutas de Ahorros (migrado a componentes)
        _routeFactories["Ahorros"] = CrearAhorroFichaViewModel;
        _routeFactories["AperturaAhorro"] = CrearAhorroAperturaViewModel;
        _routeFactories["DepositoAhorro"] = () => CrearAhorroOperacionViewModel(true);
        _routeFactories["RetiroAhorro"] = () => CrearAhorroOperacionViewModel(false);
        _routeFactories["MantenimientoAhorro"] = CrearAhorroMantenimientoViewModel;
        _routeFactories["LiquidacionAhorro"] = CrearAhorroMantenimientoViewModel;
        // DPF (sidebar): reutilizan pantallas de ahorros existentes
        _routeFactories["DepositoPlazoFijo"] = CrearAhorroAperturaViewModel;
        _routeFactories["PagosPlazoFijo"] = CrearAhorroFichaViewModel;
        _routeFactories["InteresAnticipado"] = CrearAhorroMantenimientoViewModel;

        // Rutas de Aportes (migrado a componentes)
        _routeFactories["Aportes"] = CrearAporteFichaViewModel;
        _routeFactories["AperturaAporte"] = CrearAporteAperturaViewModel;
        _routeFactories["CompraCertificados"] = CrearAporteCompraViewModel;
        _routeFactories["CierreAporte"] = CrearAporteMantenimientoViewModel;
        _routeFactories["LiquidacionAporte"] = CrearAporteMantenimientoViewModel;
        _routeFactories["ExcedentesAporte"] = CrearAporteMantenimientoViewModel;

        // Rutas de Créditos (migrado a componentes)
        _routeFactories["Creditos"] = CrearCreditoFichaViewModel;
        _routeFactories["Prestamos"] = CrearCreditoFichaViewModel;
        _routeFactories["SolicitudCredito"] = CrearCreditoSolicitudViewModel;
        _routeFactories["NuevoCredito"] = CrearCreditoSolicitudViewModel;
        _routeFactories["CobroCredito"] = CrearCreditoCobranzaViewModel;
        _routeFactories["AprobacionCredito"] = CrearCreditoAprobacionViewModel;
        _routeFactories["CarteraCredito"] = CrearCreditoCarteraViewModel;
        _routeFactories["Restructuracion"] = CrearCreditoCarteraViewModel;
        _routeFactories["CobranzaRecuperacion"] = CrearCreditoCarteraViewModel;

        // Rutas de Reportes (catálogo SEPS en PDF/Excel)
        _routeFactories["Reportes"] = CrearReportesViewModel;

        // Rutas de Contabilidad (migrado a componentes)
        _routeFactories["LibroDiario"] = CrearLibroDiarioViewModel;
        _routeFactories["Balance"] = CrearBalanceViewModel;
        _routeFactories["AsientoManual"] = CrearAsientoManualViewModel;
        _routeFactories["PeriodoContable"] = CrearPeriodoContableViewModel;
        _routeFactories["PlanCuentas"] = CrearPlanCuentasViewModel;

        // Rutas de Seguridad (migrado a componentes)
        _routeFactories["Seguridad"] = CrearUsuariosViewModel;
        _routeFactories["UsuariosSistema"] = CrearUsuariosViewModel;
        _routeFactories["RolesPermisos"] = CrearRolesViewModel;
        _routeFactories["CambiarClave"] = CrearClaveViewModel;

        // Rutas del Módulo de Configuración / Catálogo de Productos
        _routeFactories["Productos"] = () => ObtenerProductosViewModel(0);
        _routeFactories["ProductosCredito"] = () => ObtenerProductosViewModel(0);
        _routeFactories["ProductosAhorro"] = () => ObtenerProductosViewModel(1);
        _routeFactories["ProductosAporte"] = () => ObtenerProductosViewModel(2);

        // Rutas de Ventanilla (migrado a componentes)
        _routeFactories["TurnoCaja"] = CrearVentanillaViewModel;
        _routeFactories["AperturaTurno"] = CrearCajaAperturaViewModel;
        _routeFactories["ArqueoCaja"] = CrearCajaArqueoViewModel;
        _routeFactories["HistorialTurnos"] = CrearCajaHistorialViewModel;

        // Rutas del Módulo de Configuración / Terminales de Caja
        _routeFactories["TerminalesCaja"] = () => ObtenerConfigCajasViewModel();

        // Personal de la caja
        _routeFactories["Personal"] = CrearPersonalViewModel;

        // Agencias y sucursales
        _routeFactories["Sucursales"] = CrearSucursalesViewModel;

        // Portadas por módulo (estilo Accounting): resuelven los grupos Menu*
        // del sidebar que no tienen pantalla propia.
        _routeFactories["MenuSocios"] = () => CrearLanding<ViewModels.Navigation.SociosLandingViewModel>();
        _routeFactories["MenuPrestamos"] = () => CrearLanding<ViewModels.Navigation.CreditosLandingViewModel>();
        _routeFactories["MenuAhorros"] = () => CrearLanding<ViewModels.Navigation.CaptacionesLandingViewModel>();
        _routeFactories["MenuAportes"] = () => CrearLanding<ViewModels.Navigation.CaptacionesLandingViewModel>();
        _routeFactories["MenuDPF"] = () => CrearLanding<ViewModels.Navigation.CaptacionesLandingViewModel>();
        _routeFactories["MenuVentanilla"] = () => CrearLanding<ViewModels.Navigation.CajaLandingViewModel>();
        _routeFactories["MenuProductos"] = () => CrearLanding<ViewModels.Navigation.AdminLandingViewModel>();
        _routeFactories["MenuPuntosCaja"] = () => CrearLanding<ViewModels.Navigation.AdminLandingViewModel>();
        _routeFactories["MenuCatalogos"] = () => CrearLanding<ViewModels.Navigation.AdminLandingViewModel>();
        _routeFactories["Caja"] = () => CrearLanding<ViewModels.Navigation.CajaLandingViewModel>();
        _routeFactories["Contabilidad"] = () => CrearLanding<ViewModels.Navigation.ContabilidadLandingViewModel>();
        _routeFactories["Administracion"] = () => CrearLanding<ViewModels.Navigation.AdminLandingViewModel>();

        // Rutas del Módulo de Configuración / Catálogos del Sistema
        _routeFactories["CatalogosMediosPago"] = () => ObtenerConfigCatalogosViewModel(0);
        _routeFactories["CatalogosCalendario"] = () => ObtenerConfigCatalogosViewModel(1);
        _routeFactories["CatalogosRiesgo"] = () => ObtenerConfigCatalogosViewModel(2);
        _routeFactories["CatalogosProcesos"] = () => ObtenerConfigCatalogosViewModel(3);

        navigationStore.CurrentViewModel = _routeFactories["Dashboard"]();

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

    /// <summary>
    /// Módulo activo de la topbar (Socios, Creditos, Captaciones, Caja,
    /// Contabilidad, Admin). Nulo cuando la ruta no pertenece a un módulo.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EsModuloSocios))]
    [NotifyPropertyChangedFor(nameof(EsModuloCreditos))]
    [NotifyPropertyChangedFor(nameof(EsModuloCaptaciones))]
    [NotifyPropertyChangedFor(nameof(EsModuloCaja))]
    [NotifyPropertyChangedFor(nameof(EsModuloContabilidad))]
    [NotifyPropertyChangedFor(nameof(EsModuloAdmin))]
    private string? _moduloActual;

    public bool EsModuloSocios => ModuloActual == "Socios";
    public bool EsModuloCreditos => ModuloActual == "Creditos";
    public bool EsModuloCaptaciones => ModuloActual == "Captaciones";
    public bool EsModuloCaja => ModuloActual == "Caja";
    public bool EsModuloReportes => ModuloActual == "Reportes";
    public bool EsModuloContabilidad => ModuloActual == "Contabilidad";
    public bool EsModuloAdmin => ModuloActual == "Admin";

    private static readonly Dictionary<string, string> ModulosPorRuta = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Socios"] = "Socios",
        ["RegistrarSocio"] = "Socios",
        ["FichaSocio"] = "Socios",
        ["EditarSocio"] = "Socios",
        ["Clientes"] = "Socios",
        ["PadronClientes"] = "Socios",
        ["RegistrarCliente"] = "Socios",
        ["ActualizarCliente"] = "Socios",
        ["FichaCliente"] = "Socios",
        ["Creditos"] = "Creditos",
        ["Prestamos"] = "Creditos",
        ["SolicitudCredito"] = "Creditos",
        ["NuevoCredito"] = "Creditos",
        ["CobroCredito"] = "Creditos",
        ["AprobacionCredito"] = "Creditos",
        ["CarteraCredito"] = "Creditos",
        ["Restructuracion"] = "Creditos",
        ["CobranzaRecuperacion"] = "Creditos",
        ["Ahorros"] = "Captaciones",
        ["AperturaAhorro"] = "Captaciones",
        ["DepositoAhorro"] = "Captaciones",
        ["RetiroAhorro"] = "Captaciones",
        ["MantenimientoAhorro"] = "Captaciones",
        ["LiquidacionAhorro"] = "Captaciones",
        ["DepositoPlazoFijo"] = "Captaciones",
        ["PagosPlazoFijo"] = "Captaciones",
        ["InteresAnticipado"] = "Captaciones",
        ["Aportes"] = "Captaciones",
        ["AperturaAporte"] = "Captaciones",
        ["CompraCertificados"] = "Captaciones",
        ["CierreAporte"] = "Captaciones",
        ["LiquidacionAporte"] = "Captaciones",
        ["ExcedentesAporte"] = "Captaciones",
        ["MenuSocios"] = "Socios",
        ["MenuPrestamos"] = "Creditos",
        ["MenuAhorros"] = "Captaciones",
        ["MenuAportes"] = "Captaciones",
        ["MenuDPF"] = "Captaciones",
        ["MenuVentanilla"] = "Caja",
        ["MenuProductos"] = "Admin",
        ["MenuPuntosCaja"] = "Admin",
        ["MenuCatalogos"] = "Admin",
        ["Caja"] = "Caja",
        ["Reportes"] = "Reportes",
        ["Contabilidad"] = "Contabilidad",
        ["Administracion"] = "Admin",
        ["TurnoCaja"] = "Caja",
        ["AperturaTurno"] = "Caja",
        ["ArqueoCaja"] = "Caja",
        ["HistorialTurnos"] = "Caja",
        ["LibroDiario"] = "Contabilidad",
        ["Balance"] = "Contabilidad",
        ["AsientoManual"] = "Contabilidad",
        ["PeriodoContable"] = "Contabilidad",
        ["PlanCuentas"] = "Contabilidad",
        ["Seguridad"] = "Admin",
        ["UsuariosSistema"] = "Admin",
        ["RolesPermisos"] = "Admin",
        ["CambiarClave"] = "Admin",
        ["Productos"] = "Admin",
        ["ProductosCredito"] = "Admin",
        ["ProductosAhorro"] = "Admin",
        ["ProductosAporte"] = "Admin",
        ["TerminalesCaja"] = "Admin",
        ["Personal"] = "Admin",
        ["Sucursales"] = "Admin",
        ["CatalogosMediosPago"] = "Admin",
        ["CatalogosCalendario"] = "Admin",
        ["CatalogosRiesgo"] = "Admin",
        ["CatalogosProcesos"] = "Admin",
    };

    public bool SidebarCollapsed => SidebarViewModel.IsCollapsed;

    public MaterialIconKind SidebarChevronKind =>
        SidebarViewModel.IsCollapsed ? MaterialIconKind.ChevronRight : MaterialIconKind.ChevronLeft;

    public ObservableCollection<SICAFIN.Application.Notificaciones.NotificacionDto> Notificaciones { get; } = new();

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
            ModuloActual = ModulosPorRuta.TryGetValue(routeKey, out var modulo) ? modulo : null;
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
    private void AbrirBusqueda()
    {
        navigationStore.ShowModal(new ViewModels.Dialogs.GlobalSearchViewModel(_mediator, navigationStore));
    }

    private ViewModelBase CrearLanding<TLanding>()
        where TLanding : ViewModels.Navigation.ModuleLandingViewModel
    {
        var vm = _viewModelFactory.Crear<TLanding>();
        vm.SetNavigationStore(navigationStore);
        return vm;
    }

    private ViewModels.Reportes.ReportesViewModel CrearReportesViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Reportes.ReportesViewModel>();
        vm.SetNavigationStore(navigationStore);
        return vm;
    }

    private ViewModels.Home.HomeViewModel CrearHomeViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Home.HomeViewModel>();
        vm.SetNavigationStore(navigationStore);
        vm.Inicializar(_userName, _userRole);
        return vm;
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
        _ = MarcarLeidasAsync();
    }

    private async Task MarcarLeidasAsync()
    {
        try
        {
            var ct = CancellationToken.None;
            foreach (var n in Notificaciones.ToList())
            {
                await _mediator.Send(
                    new SICAFIN.Application.Notificaciones.MarcarNotificacionLeida(n.Id, _sesion.UsuarioId),
                    ct);
            }
        }
        catch
        {
        }
        finally
        {
            Notificaciones.Clear();
            UnreadCount = 0;
        }
    }

    /// <summary>
    /// Buzón de avisos (mora y sistema): carga los pendientes de la sucursal
    /// matriz al iniciar el shell. Sin pendientes, la campanita queda vacía.
    /// </summary>
    private async Task CargarNotificacionesAsync()
    {
        try
        {
            var ct = CancellationToken.None;
            var sucs = await _mediator.Send(new SICAFIN.Application.Clientes.Consultas.ListarSucursales(), ct);
            var matriz = sucs.EsExitoso
                ? sucs.Valor.FirstOrDefault(s => s.EsMatriz)?.Id
                    ?? (sucs.Valor.Count > 0 ? sucs.Valor[0].Id : null)
                : null;
            if (matriz is null)
                return;

            var pendientes = await _mediator.Send(
                new SICAFIN.Application.Notificaciones.ListarPendientes(matriz.Value), ct);
            if (!pendientes.EsExitoso)
                return;

            Notificaciones.Clear();
            foreach (var n in pendientes.Valor)
                Notificaciones.Add(n);
            UnreadCount = Notificaciones.Count;
        }
        catch
        {
        }
    }

    private ViewModels.Seguridad.UsuariosViewModel CrearUsuariosViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Seguridad.UsuariosViewModel>();
        vm.SetNavigationStore(navigationStore);
        return vm;
    }

    private ViewModels.Seguridad.RolesViewModel CrearRolesViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Seguridad.RolesViewModel>();
        vm.SetNavigationStore(navigationStore);
        return vm;
    }

    private ViewModels.Seguridad.ClaveViewModel CrearClaveViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Seguridad.ClaveViewModel>();
        vm.SetNavigationStore(navigationStore);
        return vm;
    }

    private SociosListViewModel CrearSociosListViewModel()
    {
        var vm = _viewModelFactory.Crear<SociosListViewModel>();
        vm.SetNavigationStore(navigationStore);
        return vm;
    }

    private SocioRegistroViewModel CrearSocioRegistroViewModel()
    {
        var vm = _viewModelFactory.Crear<SocioRegistroViewModel>();
        vm.SetNavigationStore(navigationStore);
        return vm;
    }

    private SocioFichaViewModel CrearSocioFichaViewModel()
    {
        var vm = _viewModelFactory.Crear<SocioFichaViewModel>();
        vm.SetNavigationStore(navigationStore);
        if (_parametroNavegacion is Guid clienteId)
        {
            vm.CargarAsync(clienteId, CancellationToken.None);
        }
        return vm;
    }

    private SocioEditarViewModel CrearSocioEditarViewModel()
    {
        var vm = _viewModelFactory.Crear<SocioEditarViewModel>();
        vm.SetNavigationStore(navigationStore);
        if (_parametroNavegacion is Guid clienteId)
        {
            vm.CargarAsync(clienteId, CancellationToken.None);
        }
        return vm;
    }

    private PersonalViewModel CrearPersonalViewModel()
    {
        var vm = _viewModelFactory.Crear<PersonalViewModel>();
        vm.SetNavigationStore(navigationStore);
        return vm;
    }

    private ViewModels.Configuracion.Sucursales.SucursalesViewModel CrearSucursalesViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Configuracion.Sucursales.SucursalesViewModel>();
        vm.SetNavigationStore(navigationStore);
        return vm;
    }

    private ViewModels.Creditos.CreditoFichaViewModel CrearCreditoFichaViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Creditos.CreditoFichaViewModel>();
        vm.SetNavigationStore(navigationStore);
        switch (_parametroNavegacion)
        {
            case ViewModels.Creditos.CreditoParams p:
                vm.CargarPorId(p.CreditoId);
                break;
            case Guid clienteId:
                vm.CargarPorSocio(clienteId);
                break;
        }

        return vm;
    }

    private ViewModels.Creditos.CreditoSolicitudViewModel CrearCreditoSolicitudViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Creditos.CreditoSolicitudViewModel>();
        vm.SetNavigationStore(navigationStore);
        return vm;
    }

    private ViewModels.Creditos.CreditoCobranzaViewModel CrearCreditoCobranzaViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Creditos.CreditoCobranzaViewModel>();
        vm.SetNavigationStore(navigationStore);
        if (_parametroNavegacion is ViewModels.Creditos.CreditoParams p)
        {
            vm.Inicializar(p);
        }

        return vm;
    }

    private ViewModels.Creditos.CreditoAprobacionViewModel CrearCreditoAprobacionViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Creditos.CreditoAprobacionViewModel>();
        vm.SetNavigationStore(navigationStore);
        vm.Inicializar(_parametroNavegacion as ViewModels.Creditos.CreditoParams);
        return vm;
    }

    private ViewModels.Creditos.CreditoCarteraViewModel CrearCreditoCarteraViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Creditos.CreditoCarteraViewModel>();
        vm.SetNavigationStore(navigationStore);
        vm.Inicializar(_parametroNavegacion as ViewModels.Creditos.CreditoParams);
        return vm;
    }

    private ViewModels.Captaciones.Aportes.AporteFichaViewModel CrearAporteFichaViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Captaciones.Aportes.AporteFichaViewModel>();
        vm.SetNavigationStore(navigationStore);
        switch (_parametroNavegacion)
        {
            case Guid clienteId:
                vm.CargarPorSocio(clienteId);
                break;
            case string numero:
                vm.CargarPorNumero(numero);
                break;
        }

        return vm;
    }

    private ViewModels.Captaciones.Aportes.AporteAperturaViewModel CrearAporteAperturaViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Captaciones.Aportes.AporteAperturaViewModel>();
        vm.SetNavigationStore(navigationStore);
        return vm;
    }

    private ViewModels.Captaciones.Aportes.AporteCompraViewModel CrearAporteCompraViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Captaciones.Aportes.AporteCompraViewModel>();
        vm.SetNavigationStore(navigationStore);
        if (_parametroNavegacion is ViewModels.Captaciones.Aportes.AporteCuentaParams p)
        {
            vm.Inicializar(p);
        }

        return vm;
    }

    private ViewModels.Captaciones.Aportes.AporteMantenimientoViewModel CrearAporteMantenimientoViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Captaciones.Aportes.AporteMantenimientoViewModel>();
        vm.SetNavigationStore(navigationStore);
        vm.Inicializar(_parametroNavegacion as ViewModels.Captaciones.Aportes.AporteCuentaParams);
        return vm;
    }

    private ViewModels.Captaciones.Ahorros.AhorroFichaViewModel CrearAhorroFichaViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Captaciones.Ahorros.AhorroFichaViewModel>();
        vm.SetNavigationStore(navigationStore);
        if (_parametroNavegacion is string numero)
        {
            vm.CargarPorNumero(numero);
        }

        return vm;
    }

    private ViewModels.Captaciones.Ahorros.AhorroAperturaViewModel CrearAhorroAperturaViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Captaciones.Ahorros.AhorroAperturaViewModel>();
        vm.SetNavigationStore(navigationStore);
        return vm;
    }

    private ViewModels.Captaciones.Ahorros.AhorroOperacionViewModel CrearAhorroOperacionViewModel(bool esDeposito)
    {
        var vm = _viewModelFactory.Crear<ViewModels.Captaciones.Ahorros.AhorroOperacionViewModel>();
        vm.SetNavigationStore(navigationStore);
        var parametros = _parametroNavegacion switch
        {
            ViewModels.Captaciones.Ahorros.AhorroOperacionParams p => p,
            string numero => new ViewModels.Captaciones.Ahorros.AhorroOperacionParams(numero, esDeposito),
            _ => null,
        };
        if (parametros is not null)
        {
            vm.Inicializar(parametros);
        }

        return vm;
    }

    private ViewModels.Captaciones.Ahorros.AhorroMantenimientoViewModel CrearAhorroMantenimientoViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Captaciones.Ahorros.AhorroMantenimientoViewModel>();
        vm.SetNavigationStore(navigationStore);
        if (_parametroNavegacion is string numero)
        {
            vm.CargarPorNumero(numero);
        }

        return vm;
    }

    private ProductosViewModel ObtenerProductosViewModel(int tabIndex)
    {
        var vm = _viewModelFactory.Crear<ProductosViewModel>();
        vm.SetNavigationStore(navigationStore);
        vm.ActivarTab(tabIndex);
        return vm;
    }

    private ViewModels.Ventanilla.VentanillaViewModel CrearVentanillaViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Ventanilla.VentanillaViewModel>();
        vm.SetNavigationStore(navigationStore);
        return vm;
    }

    private ViewModels.Ventanilla.CajaAperturaViewModel CrearCajaAperturaViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Ventanilla.CajaAperturaViewModel>();
        vm.SetNavigationStore(navigationStore);
        return vm;
    }

    private ViewModels.Ventanilla.CajaArqueoViewModel CrearCajaArqueoViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Ventanilla.CajaArqueoViewModel>();
        vm.SetNavigationStore(navigationStore);
        return vm;
    }

    private ViewModels.Ventanilla.CajaHistorialViewModel CrearCajaHistorialViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Ventanilla.CajaHistorialViewModel>();
        vm.SetNavigationStore(navigationStore);
        return vm;
    }

    private ViewModels.Contabilidad.LibroDiarioViewModel CrearLibroDiarioViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Contabilidad.LibroDiarioViewModel>();
        vm.SetNavigationStore(navigationStore);
        return vm;
    }

    private ViewModels.Contabilidad.BalanceViewModel CrearBalanceViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Contabilidad.BalanceViewModel>();
        vm.SetNavigationStore(navigationStore);
        return vm;
    }

    private ViewModels.Contabilidad.AsientoManualViewModel CrearAsientoManualViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Contabilidad.AsientoManualViewModel>();
        vm.SetNavigationStore(navigationStore);
        return vm;
    }

    private ViewModels.Contabilidad.PeriodoContableViewModel CrearPeriodoContableViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Contabilidad.PeriodoContableViewModel>();
        vm.SetNavigationStore(navigationStore);
        return vm;
    }

    private ViewModels.Contabilidad.PlanCuentasViewModel CrearPlanCuentasViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Contabilidad.PlanCuentasViewModel>();
        vm.SetNavigationStore(navigationStore);
        return vm;
    }

    private ConfiguracionCajasViewModel ObtenerConfigCajasViewModel()
    {
        var vm = _viewModelFactory.Crear<ConfiguracionCajasViewModel>();
        vm.SetNavigationStore(navigationStore);
        return vm;
    }

    private ConfiguracionCatalogosViewModel ObtenerConfigCatalogosViewModel(int tabIndex)
    {
        var vm = _viewModelFactory.Crear<ConfiguracionCatalogosViewModel>();
        vm.SetNavigationStore(navigationStore);
        vm.ActivarTab(tabIndex);
        return vm;
    }
}
