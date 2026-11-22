using System.Collections.Generic;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using ConfiguracionCajasViewModel = SICAFIN.Desktop.ViewModels.Configuracion.Cajas.ConfiguracionCajasViewModel;
using ConfiguracionCatalogosViewModel = SICAFIN.Desktop.ViewModels.Configuracion.Catalogos.ConfiguracionCatalogosViewModel;
using ProductosViewModel = SICAFIN.Desktop.ViewModels.Configuracion.Productos.ProductosViewModel;
using SICAFIN.Desktop.Navigation.Routes;

namespace SICAFIN.Desktop.Shell;

/// <summary>
/// Tabla de rutas del ShellNavigator y mapa ruta-modulo de la topbar.
/// </summary>
public sealed partial class ShellNavigator
{
    private void RegistrarRutas()
    {
        // Inicio inicial por defecto
        _routeFactories[Rutas.Inicio] = CrearInicioViewModel;
        _routeFactories[Rutas.CentroNotificaciones] = CrearCentroNotificaciones;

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
        _routeFactories[Rutas.SolicitudesAhorro] = () => _viewModelFactory.Crear<ViewModels.Captaciones.Ahorros.AhorroSolicitudesViewModel>();
        _routeFactories[Rutas.TransferenciaAhorro] = CrearAhorroTransferenciaViewModel;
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
        _routeFactories[Rutas.AjustesCobranzaCredito] = CrearCreditoCobranzaViewModel;
        _routeFactories[Rutas.AprobacionCredito] = CrearCreditoAprobacionViewModel;
        _routeFactories[Rutas.DesembolsoCredito] = CrearCreditoAprobacionViewModel;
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
        _routeFactories[Rutas.CierresContables] = CrearCierresContablesViewModel;
        _routeFactories[Rutas.ResumenesAnuales] = () => _viewModelFactory.Crear<ViewModels.Contabilidad.ResumenesAnualesViewModel>();
        _routeFactories[Rutas.Respaldos] = () => _viewModelFactory.Crear<ViewModels.Configuracion.RespaldosViewModel>();
        _routeFactories[Rutas.PlanCuentas] = CrearPlanCuentasViewModel;

        // Rutas de Seguridad (migrado a componentes)
        _routeFactories[Rutas.Seguridad] = CrearUsuariosViewModel;
        _routeFactories[Rutas.UsuariosSistema] = CrearUsuariosViewModel;
        _routeFactories[Rutas.RolesPermisos] = CrearRolesViewModel;
        _routeFactories[Rutas.CambiarClave] = CrearClaveViewModel;

        // Rutas del Módulo de Configuración / Catálogo de Productos
        _routeFactories[Rutas.Productos] = () => CrearLanding<ViewModels.Navigation.ProductosLandingViewModel>();
        _routeFactories[Rutas.Organizacion] = () => CrearLanding<ViewModels.Navigation.OrganizacionLandingViewModel>();
        _routeFactories[Rutas.Sistema] = () => CrearLanding<ViewModels.Navigation.SistemaLandingViewModel>();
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
        _routeFactories[Rutas.MenuProductos] = () => CrearLanding<ViewModels.Navigation.ProductosLandingViewModel>();
        _routeFactories[Rutas.MenuPuntosCaja] = () => CrearLanding<ViewModels.Navigation.AdminLandingViewModel>();
        _routeFactories[Rutas.MenuCatalogos] = () => CrearLanding<ViewModels.Navigation.AdminLandingViewModel>();
        _routeFactories[Rutas.Caja] = () => CrearLanding<ViewModels.Navigation.CajaLandingViewModel>();
        _routeFactories[Rutas.Contabilidad] = () => CrearLanding<ViewModels.Navigation.ContabilidadLandingViewModel>();
        _routeFactories[Rutas.Administracion] = () => CrearLanding<ViewModels.Navigation.AdminLandingViewModel>();

        // Rutas del Módulo de Configuración / Catálogos del Sistema
        _routeFactories[Rutas.CatalogosCargos] = () => ObtenerConfigCatalogosViewModel(4);
        _routeFactories[Rutas.CatalogosMediosPago] = () => ObtenerConfigCatalogosViewModel(0);
        _routeFactories[Rutas.CatalogosCalendario] = () => ObtenerConfigCatalogosViewModel(1);
        _routeFactories[Rutas.CatalogosRiesgo] = () => ObtenerConfigCatalogosViewModel(2);
        _routeFactories[Rutas.CatalogosProcesos] = () => ObtenerConfigCatalogosViewModel(3);
        _routeFactories[Rutas.CatalogosFinancieros] = () => ObtenerConfigCatalogosViewModel(5);
        _routeFactories[Rutas.ServiciosExternos] = () => ObtenerConfigCatalogosViewModel(6);
        _routeFactories[Rutas.ConfiguracionGeneral] = () => ObtenerConfigCatalogosViewModel(7);
    }

    private ViewModels.Notificaciones.CentroNotificacionesViewModel CrearCentroNotificaciones()
    {
        var centro = _viewModelFactory.Crear<ViewModels.Notificaciones.CentroNotificacionesViewModel>();
        if (_parametroNavegacion is Guid id) centro.Preseleccionar(id);
        return centro;
    }

    private static readonly Dictionary<string, string> ModulosPorRuta = new(StringComparer.OrdinalIgnoreCase)
    {
        [Rutas.Socios] = Modulos.Socios,
        [Rutas.RegistrarSocio] = Modulos.Socios,
        [Rutas.FichaSocio] = Modulos.Socios,
        [Rutas.EditarSocio] = Modulos.Socios,
        [Rutas.Clientes] = Modulos.Socios,
        [Rutas.PadronClientes] = Modulos.Socios,
        [Rutas.RegistrarCliente] = Modulos.Socios,
        [Rutas.ActualizarCliente] = Modulos.Socios,
        [Rutas.FichaCliente] = Modulos.Socios,
        [Rutas.Creditos] = Modulos.Creditos,
        [Rutas.Prestamos] = Modulos.Creditos,
        [Rutas.SolicitudCredito] = Modulos.Creditos,
        [Rutas.NuevoCredito] = Modulos.Creditos,
        [Rutas.CobroCredito] = Modulos.Creditos,
        [Rutas.AjustesCobranzaCredito] = Modulos.Creditos,
        [Rutas.AprobacionCredito] = Modulos.Creditos,
        [Rutas.DesembolsoCredito] = Modulos.Creditos,
        [Rutas.CarteraCredito] = Modulos.Creditos,
        [Rutas.Restructuracion] = Modulos.Creditos,
        [Rutas.CobranzaRecuperacion] = Modulos.Creditos,
        [Rutas.Ahorros] = Modulos.Captaciones,
        [Rutas.AperturaAhorro] = Modulos.Captaciones,
        [Rutas.SolicitudesAhorro] = Modulos.Captaciones,
        [Rutas.TransferenciaAhorro] = Modulos.Captaciones,
        [Rutas.DepositoAhorro] = Modulos.Captaciones,
        [Rutas.RetiroAhorro] = Modulos.Captaciones,
        [Rutas.MantenimientoAhorro] = Modulos.Captaciones,
        [Rutas.LiquidacionAhorro] = Modulos.Captaciones,
        [Rutas.DepositoPlazoFijo] = Modulos.Captaciones,
        [Rutas.PagosPlazoFijo] = Modulos.Captaciones,
        [Rutas.InteresAnticipado] = Modulos.Captaciones,
        [Rutas.Aportes] = Modulos.Captaciones,
        [Rutas.AperturaAporte] = Modulos.Captaciones,
        [Rutas.CompraCertificados] = Modulos.Captaciones,
        [Rutas.CierreAporte] = Modulos.Captaciones,
        [Rutas.LiquidacionAporte] = Modulos.Captaciones,
        [Rutas.ExcedentesAporte] = Modulos.Captaciones,
        [Rutas.MenuSocios] = Modulos.Socios,
        [Rutas.MenuPrestamos] = Modulos.Creditos,
        [Rutas.MenuAhorros] = Modulos.Captaciones,
        [Rutas.MenuAportes] = Modulos.Captaciones,
        [Rutas.MenuDPF] = Modulos.Captaciones,
        [Rutas.MenuVentanilla] = Modulos.Caja,
        [Rutas.MenuProductos] = Modulos.Admin,
        [Rutas.MenuPuntosCaja] = Modulos.Admin,
        [Rutas.MenuCatalogos] = Modulos.Admin,
        [Rutas.Caja] = Modulos.Caja,
        [Rutas.Reportes] = Modulos.Reportes,
        [Rutas.Contabilidad] = Modulos.Contabilidad,
        [Rutas.Administracion] = Modulos.Admin,
        [Rutas.TurnoCaja] = Modulos.Caja,
        [Rutas.AperturaTurno] = Modulos.Caja,
        [Rutas.ArqueoCaja] = Modulos.Caja,
        [Rutas.HistorialTurnos] = Modulos.Caja,
        [Rutas.LibroDiario] = Modulos.Contabilidad,
        [Rutas.Balance] = Modulos.Contabilidad,
        [Rutas.AsientoManual] = Modulos.Contabilidad,
        [Rutas.PeriodoContable] = Modulos.Contabilidad,
        [Rutas.CierresContables] = Modulos.Contabilidad,
        [Rutas.ResumenesAnuales] = Modulos.Contabilidad,
        [Rutas.Respaldos] = Modulos.Admin,
        [Rutas.PlanCuentas] = Modulos.Contabilidad,
        [Rutas.Seguridad] = Modulos.Admin,
        [Rutas.UsuariosSistema] = Modulos.Admin,
        [Rutas.RolesPermisos] = Modulos.Admin,
        [Rutas.CambiarClave] = Modulos.Admin,
        [Rutas.Productos] = Modulos.Admin,
        [Rutas.Organizacion] = Modulos.Admin,
        [Rutas.Sistema] = Modulos.Admin,
        [Rutas.ProductosCredito] = Modulos.Admin,
        [Rutas.ProductosAhorro] = Modulos.Admin,
        [Rutas.ProductosAporte] = Modulos.Admin,
        [Rutas.TerminalesCaja] = Modulos.Admin,
        [Rutas.Personal] = Modulos.Admin,
        [Rutas.Sucursales] = Modulos.Admin,
        [Rutas.CatalogosCargos] = Modulos.Admin,
        [Rutas.CatalogosMediosPago] = Modulos.Admin,
        [Rutas.CatalogosCalendario] = Modulos.Admin,
        [Rutas.CatalogosRiesgo] = Modulos.Admin,
        [Rutas.CatalogosProcesos] = Modulos.Admin,
        [Rutas.CatalogosFinancieros] = Modulos.Admin,
        [Rutas.ServiciosExternos] = Modulos.Admin,
        [Rutas.ConfiguracionGeneral] = Modulos.Admin,
    };
}
