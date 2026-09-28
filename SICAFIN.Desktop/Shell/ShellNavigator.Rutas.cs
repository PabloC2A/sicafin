using System;
using System.Collections.Generic;
using SICAFIN.Desktop.Navigation;
using CommunityToolkit.Mvvm.ComponentModel;
using ProductosViewModel = SICAFIN.Desktop.ViewModels.Configuracion.Productos.ProductosViewModel;
using ConfiguracionCajasViewModel = SICAFIN.Desktop.ViewModels.Configuracion.Cajas.ConfiguracionCajasViewModel;
using ConfiguracionCatalogosViewModel = SICAFIN.Desktop.ViewModels.Configuracion.Catalogos.ConfiguracionCatalogosViewModel;

namespace SICAFIN.Desktop.Shell;

/// <summary>
/// Tabla de rutas del ShellNavigator y mapa ruta-modulo de la topbar.
/// </summary>
public sealed partial class ShellNavigator
{
    private void RegistrarRutas()
    {
        // Dashboard inicial por defecto
        _routeFactories[Rutas.Dashboard] = CrearHomeViewModel;

        // Socios (migrado a componentes)
        _routeFactories[Rutas.Socios] = CrearSociosListViewModel;
        _routeFactories[Rutas.RegistrarSocio] = CrearSocioRegistroViewModel;
        _routeFactories[Rutas.FichaSocio] = CrearSocioFichaViewModel;
        _routeFactories[Rutas.EditarSocio] = CrearSocioEditarViewModel;
        // Aliases de rutas anteriores
        _routeFactories[Rutas.Clientes] = CrearSociosListViewModel;
        _routeFactories[Rutas.PadronClientes] = CrearSociosListViewModel;
        _routeFactories[Rutas.RegistrarCliente] = CrearSocioRegistroViewModel;
        _routeFactories[Rutas.ActualizarCliente] = CrearSocioFichaViewModel;
        _routeFactories[Rutas.FichaCliente] = CrearSocioFichaViewModel;

        // Rutas de Ahorros (migrado a componentes)
        _routeFactories[Rutas.Ahorros] = CrearAhorroFichaViewModel;
        _routeFactories[Rutas.AperturaAhorro] = CrearAhorroAperturaViewModel;
        _routeFactories[Rutas.DepositoAhorro] = () => CrearAhorroOperacionViewModel(true);
        _routeFactories[Rutas.RetiroAhorro] = () => CrearAhorroOperacionViewModel(false);
        _routeFactories[Rutas.MantenimientoAhorro] = CrearAhorroMantenimientoViewModel;
        _routeFactories[Rutas.LiquidacionAhorro] = CrearAhorroMantenimientoViewModel;
        // DPF (sidebar): reutilizan pantallas de ahorros existentes
        _routeFactories[Rutas.DepositoPlazoFijo] = CrearAhorroAperturaViewModel;
        _routeFactories[Rutas.PagosPlazoFijo] = CrearAhorroFichaViewModel;
        _routeFactories[Rutas.InteresAnticipado] = CrearAhorroMantenimientoViewModel;

        // Rutas de Aportes (migrado a componentes)
        _routeFactories[Rutas.Aportes] = CrearAporteFichaViewModel;
        _routeFactories[Rutas.AperturaAporte] = CrearAporteAperturaViewModel;
        _routeFactories[Rutas.CompraCertificados] = CrearAporteCompraViewModel;
        _routeFactories[Rutas.CierreAporte] = CrearAporteMantenimientoViewModel;
        _routeFactories[Rutas.LiquidacionAporte] = CrearAporteMantenimientoViewModel;
        _routeFactories[Rutas.ExcedentesAporte] = CrearAporteMantenimientoViewModel;

        // Rutas de Créditos (migrado a componentes)
        _routeFactories[Rutas.Creditos] = CrearCreditoFichaViewModel;
        _routeFactories[Rutas.Prestamos] = CrearCreditoFichaViewModel;
        _routeFactories[Rutas.SolicitudCredito] = CrearCreditoSolicitudViewModel;
        _routeFactories[Rutas.NuevoCredito] = CrearCreditoSolicitudViewModel;
        _routeFactories[Rutas.CobroCredito] = CrearCreditoCobranzaViewModel;
        _routeFactories[Rutas.AprobacionCredito] = CrearCreditoAprobacionViewModel;
        _routeFactories[Rutas.CarteraCredito] = CrearCreditoCarteraViewModel;
        _routeFactories[Rutas.Restructuracion] = CrearCreditoCarteraViewModel;
        _routeFactories[Rutas.CobranzaRecuperacion] = CrearCreditoCarteraViewModel;

        // Rutas de Reportes (catálogo SEPS en PDF/Excel)
        _routeFactories[Rutas.Reportes] = CrearReportesViewModel;

        // Rutas de Contabilidad (migrado a componentes)
        _routeFactories[Rutas.LibroDiario] = CrearLibroDiarioViewModel;
        _routeFactories[Rutas.Balance] = CrearBalanceViewModel;
        _routeFactories[Rutas.AsientoManual] = CrearAsientoManualViewModel;
        _routeFactories[Rutas.PeriodoContable] = CrearPeriodoContableViewModel;
        _routeFactories[Rutas.PlanCuentas] = CrearPlanCuentasViewModel;

        // Rutas de Seguridad (migrado a componentes)
        _routeFactories[Rutas.Seguridad] = CrearUsuariosViewModel;
        _routeFactories[Rutas.UsuariosSistema] = CrearUsuariosViewModel;
        _routeFactories[Rutas.RolesPermisos] = CrearRolesViewModel;
        _routeFactories[Rutas.CambiarClave] = CrearClaveViewModel;

        // Rutas del Módulo de Configuración / Catálogo de Productos
        _routeFactories[Rutas.Productos] = () => ObtenerProductosViewModel(0);
        _routeFactories[Rutas.ProductosCredito] = () => ObtenerProductosViewModel(0);
        _routeFactories[Rutas.ProductosAhorro] = () => ObtenerProductosViewModel(1);
        _routeFactories[Rutas.ProductosAporte] = () => ObtenerProductosViewModel(2);

        // Rutas de Ventanilla (migrado a componentes)
        _routeFactories[Rutas.TurnoCaja] = CrearVentanillaViewModel;
        _routeFactories[Rutas.AperturaTurno] = CrearCajaAperturaViewModel;
        _routeFactories[Rutas.ArqueoCaja] = CrearCajaArqueoViewModel;
        _routeFactories[Rutas.HistorialTurnos] = CrearCajaHistorialViewModel;

        // Rutas del Módulo de Configuración / Terminales de Caja
        _routeFactories[Rutas.TerminalesCaja] = () => ObtenerConfigCajasViewModel();

        // Personal de la caja
        _routeFactories[Rutas.Personal] = CrearPersonalViewModel;

        // Agencias y sucursales
        _routeFactories[Rutas.Sucursales] = CrearSucursalesViewModel;

        // Portadas por módulo (estilo Accounting): resuelven los grupos Menu*
        // del sidebar que no tienen pantalla propia.
        _routeFactories[Rutas.MenuSocios] = () => CrearLanding<ViewModels.Navigation.SociosLandingViewModel>();
        _routeFactories[Rutas.MenuPrestamos] = () => CrearLanding<ViewModels.Navigation.CreditosLandingViewModel>();
        _routeFactories[Rutas.MenuAhorros] = () => CrearLanding<ViewModels.Navigation.CaptacionesLandingViewModel>();
        _routeFactories[Rutas.MenuAportes] = () => CrearLanding<ViewModels.Navigation.CaptacionesLandingViewModel>();
        _routeFactories[Rutas.MenuDPF] = () => CrearLanding<ViewModels.Navigation.CaptacionesLandingViewModel>();
        _routeFactories[Rutas.MenuVentanilla] = () => CrearLanding<ViewModels.Navigation.CajaLandingViewModel>();
        _routeFactories[Rutas.MenuProductos] = () => CrearLanding<ViewModels.Navigation.AdminLandingViewModel>();
        _routeFactories[Rutas.MenuPuntosCaja] = () => CrearLanding<ViewModels.Navigation.AdminLandingViewModel>();
        _routeFactories[Rutas.MenuCatalogos] = () => CrearLanding<ViewModels.Navigation.AdminLandingViewModel>();
        _routeFactories[Rutas.Caja] = () => CrearLanding<ViewModels.Navigation.CajaLandingViewModel>();
        _routeFactories[Rutas.Contabilidad] = () => CrearLanding<ViewModels.Navigation.ContabilidadLandingViewModel>();
        _routeFactories[Rutas.Administracion] = () => CrearLanding<ViewModels.Navigation.AdminLandingViewModel>();

        // Rutas del Módulo de Configuración / Catálogos del Sistema
        _routeFactories[Rutas.CatalogosMediosPago] = () => ObtenerConfigCatalogosViewModel(0);
        _routeFactories[Rutas.CatalogosCalendario] = () => ObtenerConfigCatalogosViewModel(1);
        _routeFactories[Rutas.CatalogosRiesgo] = () => ObtenerConfigCatalogosViewModel(2);
        _routeFactories[Rutas.CatalogosProcesos] = () => ObtenerConfigCatalogosViewModel(3);
    }

    private static readonly Dictionary<string, string> ModulosPorRuta = new(StringComparer.OrdinalIgnoreCase)
    {
        [Rutas.Socios] = "Socios",
        [Rutas.RegistrarSocio] = "Socios",
        [Rutas.FichaSocio] = "Socios",
        [Rutas.EditarSocio] = "Socios",
        [Rutas.Clientes] = "Socios",
        [Rutas.PadronClientes] = "Socios",
        [Rutas.RegistrarCliente] = "Socios",
        [Rutas.ActualizarCliente] = "Socios",
        [Rutas.FichaCliente] = "Socios",
        [Rutas.Creditos] = "Creditos",
        [Rutas.Prestamos] = "Creditos",
        [Rutas.SolicitudCredito] = "Creditos",
        [Rutas.NuevoCredito] = "Creditos",
        [Rutas.CobroCredito] = "Creditos",
        [Rutas.AprobacionCredito] = "Creditos",
        [Rutas.CarteraCredito] = "Creditos",
        [Rutas.Restructuracion] = "Creditos",
        [Rutas.CobranzaRecuperacion] = "Creditos",
        [Rutas.Ahorros] = "Captaciones",
        [Rutas.AperturaAhorro] = "Captaciones",
        [Rutas.DepositoAhorro] = "Captaciones",
        [Rutas.RetiroAhorro] = "Captaciones",
        [Rutas.MantenimientoAhorro] = "Captaciones",
        [Rutas.LiquidacionAhorro] = "Captaciones",
        [Rutas.DepositoPlazoFijo] = "Captaciones",
        [Rutas.PagosPlazoFijo] = "Captaciones",
        [Rutas.InteresAnticipado] = "Captaciones",
        [Rutas.Aportes] = "Captaciones",
        [Rutas.AperturaAporte] = "Captaciones",
        [Rutas.CompraCertificados] = "Captaciones",
        [Rutas.CierreAporte] = "Captaciones",
        [Rutas.LiquidacionAporte] = "Captaciones",
        [Rutas.ExcedentesAporte] = "Captaciones",
        [Rutas.MenuSocios] = "Socios",
        [Rutas.MenuPrestamos] = "Creditos",
        [Rutas.MenuAhorros] = "Captaciones",
        [Rutas.MenuAportes] = "Captaciones",
        [Rutas.MenuDPF] = "Captaciones",
        [Rutas.MenuVentanilla] = "Caja",
        [Rutas.MenuProductos] = "Admin",
        [Rutas.MenuPuntosCaja] = "Admin",
        [Rutas.MenuCatalogos] = "Admin",
        [Rutas.Caja] = "Caja",
        [Rutas.Reportes] = "Reportes",
        [Rutas.Contabilidad] = "Contabilidad",
        [Rutas.Administracion] = "Admin",
        [Rutas.TurnoCaja] = "Caja",
        [Rutas.AperturaTurno] = "Caja",
        [Rutas.ArqueoCaja] = "Caja",
        [Rutas.HistorialTurnos] = "Caja",
        [Rutas.LibroDiario] = "Contabilidad",
        [Rutas.Balance] = "Contabilidad",
        [Rutas.AsientoManual] = "Contabilidad",
        [Rutas.PeriodoContable] = "Contabilidad",
        [Rutas.PlanCuentas] = "Contabilidad",
        [Rutas.Seguridad] = "Admin",
        [Rutas.UsuariosSistema] = "Admin",
        [Rutas.RolesPermisos] = "Admin",
        [Rutas.CambiarClave] = "Admin",
        [Rutas.Productos] = "Admin",
        [Rutas.ProductosCredito] = "Admin",
        [Rutas.ProductosAhorro] = "Admin",
        [Rutas.ProductosAporte] = "Admin",
        [Rutas.TerminalesCaja] = "Admin",
        [Rutas.Personal] = "Admin",
        [Rutas.Sucursales] = "Admin",
        [Rutas.CatalogosMediosPago] = "Admin",
        [Rutas.CatalogosCalendario] = "Admin",
        [Rutas.CatalogosRiesgo] = "Admin",
        [Rutas.CatalogosProcesos] = "Admin",
    };
}
