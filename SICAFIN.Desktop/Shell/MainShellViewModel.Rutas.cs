using System;
using System.Collections.Generic;
using SICAFIN.Desktop.Navigation;
using CommunityToolkit.Mvvm.ComponentModel;
using ViewModelBase = SICAFIN.Desktop.Navigation.ViewModelBase;
using ProductosViewModel = SICAFIN.Desktop.ViewModels.Configuracion.Productos.ProductosViewModel;
using ConfiguracionCajasViewModel = SICAFIN.Desktop.ViewModels.Configuracion.Cajas.ConfiguracionCajasViewModel;
using ConfiguracionCatalogosViewModel = SICAFIN.Desktop.ViewModels.Configuracion.Catalogos.ConfiguracionCatalogosViewModel;

namespace SICAFIN.Desktop.Shell;

/// <summary>
/// Tabla de rutas del Shell: qué fábrica de ViewModel corresponde a cada
/// routeKey, y a qué módulo de la topbar pertenece cada ruta.
/// </summary>
public sealed partial class MainShellViewModel
{
    private void RegistrarRutas()
    {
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
    }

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
}
