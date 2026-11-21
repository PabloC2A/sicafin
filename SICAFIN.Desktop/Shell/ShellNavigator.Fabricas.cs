using System.Threading;
using System;
using ConfiguracionCajasViewModel = SICAFIN.Desktop.ViewModels.Configuracion.Cajas.ConfiguracionCajasViewModel;
using ConfiguracionCatalogosViewModel = SICAFIN.Desktop.ViewModels.Configuracion.Catalogos.ConfiguracionCatalogosViewModel;
using ProductosViewModel = SICAFIN.Desktop.ViewModels.Configuracion.Productos.ProductosViewModel;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Navigation.Models;
using SICAFIN.Desktop.Presentation.Validation;
using SICAFIN.Desktop.ViewModels.Navigation;
using SICAFIN.Desktop.ViewModels.Personal;
using SICAFIN.Desktop.ViewModels.Socios;

namespace SICAFIN.Desktop.Shell;

/// <summary>
/// Fábricas de ViewModel por pantalla del ShellNavigator, resueltas vía
/// IViewModelFactory (scope activo) e inicializadas con el parámetro de
/// navegación recibido (_parametroNavegacion).
/// </summary>
public sealed partial class ShellNavigator
{
    private ObservableViewModel CrearLanding<TLanding>()
        where TLanding : ViewModels.Navigation.ModuleLandingViewModel
    {
        var vm = _viewModelFactory.Crear<TLanding>();
        return vm;
    }

    private ViewModels.Reportes.ReportesViewModel CrearReportesViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Reportes.ReportesViewModel>();
        return vm;
    }

    private ViewModels.Inicio.InicioViewModel CrearInicioViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Inicio.InicioViewModel>();
        vm.Inicializar(_userName, _userRole);
        return vm;
    }

    private ViewModels.Seguridad.UsuariosViewModel CrearUsuariosViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Seguridad.UsuariosViewModel>();
        return vm;
    }

    private ViewModels.Seguridad.RolesViewModel CrearRolesViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Seguridad.RolesViewModel>();
        return vm;
    }

    private ViewModels.Seguridad.ClaveViewModel CrearClaveViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Seguridad.ClaveViewModel>();
        return vm;
    }

    private SociosListViewModel CrearSociosListViewModel()
    {
        var vm = _viewModelFactory.Crear<SociosListViewModel>();
        vm.Inicializar(_parametroNavegacion as SociosPadronContext);
        return vm;
    }

    private SocioRegistroViewModel CrearSocioRegistroViewModel()
    {
        var vm = _viewModelFactory.Crear<SocioRegistroViewModel>();
        return vm;
    }

    private SocioFichaViewModel CrearSocioFichaViewModel()
    {
        var vm = _viewModelFactory.Crear<SocioFichaViewModel>();
        if (_parametroNavegacion is SocioFichaContext contexto) vm.CargarDesdeContexto(contexto);
        else if (_parametroNavegacion is Guid socioId) vm.Cargar(socioId);
        return vm;
    }

    private SocioEditarViewModel CrearSocioEditarViewModel()
    {
        var vm = _viewModelFactory.Crear<SocioEditarViewModel>();
        if (_parametroNavegacion is Guid socioId)
        {
            vm.Cargar(socioId);
        }
        return vm;
    }

    private PersonalViewModel CrearPersonalViewModel()
    {
        var vm = _viewModelFactory.Crear<PersonalViewModel>();
        return vm;
    }

    private ViewModels.Configuracion.Sucursales.SucursalesViewModel CrearSucursalesViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Configuracion.Sucursales.SucursalesViewModel>();
        return vm;
    }

    private ViewModels.Creditos.CreditoFichaViewModel CrearCreditoFichaViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Creditos.CreditoFichaViewModel>();
        switch (_parametroNavegacion)
        {
            case ViewModels.Creditos.CreditoParams p:
                vm.EstablecerOrigenSocio(p.OrigenSocio);
                vm.CargarPorId(p.CreditoId);
                break;
            case Guid socioId:
                vm.CargarPorSocio(socioId);
                break;
        }

        return vm;
    }

    private ViewModels.Creditos.CreditoSolicitudViewModel CrearCreditoSolicitudViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Creditos.CreditoSolicitudViewModel>();
        if (_parametroNavegacion is SICAFIN.Application.Clientes.Dtos.ClienteDto socio) vm.SocioSolicitante = socio;
        return vm;
    }

    private ViewModels.Creditos.CreditoCobranzaViewModel CrearCreditoCobranzaViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Creditos.CreditoCobranzaViewModel>();
        if (_parametroNavegacion is ViewModels.Creditos.CreditoParams p)
        {
            vm.Inicializar(p);
        }

        return vm;
    }

    private ViewModels.Creditos.CreditoAprobacionViewModel CrearCreditoAprobacionViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Creditos.CreditoAprobacionViewModel>();
        vm.Inicializar(_parametroNavegacion as ViewModels.Creditos.CreditoParams);
        return vm;
    }

    private ViewModels.Creditos.CreditoCarteraViewModel CrearCreditoCarteraViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Creditos.CreditoCarteraViewModel>();
        vm.Inicializar(_parametroNavegacion as ViewModels.Creditos.CreditoParams);
        return vm;
    }

    private ViewModels.Captaciones.Aportes.AporteFichaViewModel CrearAporteFichaViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Captaciones.Aportes.AporteFichaViewModel>();
        switch (_parametroNavegacion)
        {
            case Guid socioId:
                vm.CargarPorSocio(socioId);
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
        if (_parametroNavegacion is SICAFIN.Application.Clientes.Dtos.ClienteDto socio) vm.Socio = socio;
        return vm;
    }

    private ViewModels.Captaciones.Aportes.AporteCompraViewModel CrearAporteCompraViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Captaciones.Aportes.AporteCompraViewModel>();
        if (_parametroNavegacion is ViewModels.Captaciones.Aportes.AporteCuentaParams p)
        {
            vm.Inicializar(p);
        }

        return vm;
    }

    private ViewModels.Captaciones.Aportes.AporteMantenimientoViewModel CrearAporteMantenimientoViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Captaciones.Aportes.AporteMantenimientoViewModel>();
        vm.Inicializar(_parametroNavegacion as ViewModels.Captaciones.Aportes.AporteCuentaParams);
        return vm;
    }

    private ViewModels.Captaciones.Ahorros.AhorroFichaViewModel CrearAhorroFichaViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Captaciones.Ahorros.AhorroFichaViewModel>();
        if (_parametroNavegacion is string numero)
        {
            vm.CargarPorNumero(numero);
        }

        return vm;
    }

    private ViewModels.Captaciones.Ahorros.AhorroAperturaViewModel CrearAhorroAperturaViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Captaciones.Ahorros.AhorroAperturaViewModel>();
        if (_parametroNavegacion is SICAFIN.Desktop.Navigation.Services.AhorroRegistroContext contexto)
        {
            vm.Socio = contexto.Socio;
            vm.ProductoId = contexto.ProductoId;
        }
        return vm;
    }

    private ViewModels.Captaciones.Ahorros.AhorroOperacionViewModel CrearAhorroOperacionViewModel(bool esDeposito)
    {
        var vm = _viewModelFactory.Crear<ViewModels.Captaciones.Ahorros.AhorroOperacionViewModel>();
        var parametros = _parametroNavegacion switch
        {
            ViewModels.Captaciones.Ahorros.AhorroOperacionParams p => p with { EsDeposito = esDeposito },
            string numero => new ViewModels.Captaciones.Ahorros.AhorroOperacionParams(numero, esDeposito),
            _ => new ViewModels.Captaciones.Ahorros.AhorroOperacionParams(string.Empty, esDeposito),
        };
        vm.Inicializar(parametros);

        return vm;
    }

    private ViewModels.Captaciones.Ahorros.AhorroTransferenciaViewModel CrearAhorroTransferenciaViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Captaciones.Ahorros.AhorroTransferenciaViewModel>();
        vm.Inicializar(_parametroNavegacion as ViewModels.Captaciones.Ahorros.AhorroTransferenciaParams);
        return vm;
    }

    private ViewModels.Captaciones.Ahorros.AhorroMantenimientoViewModel CrearAhorroMantenimientoViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Captaciones.Ahorros.AhorroMantenimientoViewModel>();
        if (_parametroNavegacion is string numero)
        {
            vm.CargarPorNumero(numero);
        }

        return vm;
    }

    private ProductosViewModel ObtenerProductosViewModel(int tabIndex)
    {
        var vm = _viewModelFactory.Crear<ProductosViewModel>();
        vm.ActivarTab(tabIndex);
        return vm;
    }

    private ViewModels.Ventanilla.VentanillaViewModel CrearVentanillaViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Ventanilla.VentanillaViewModel>();
        return vm;
    }

    private ViewModels.Ventanilla.CajaAperturaViewModel CrearCajaAperturaViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Ventanilla.CajaAperturaViewModel>();
        return vm;
    }

    private ViewModels.Ventanilla.CajaArqueoViewModel CrearCajaArqueoViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Ventanilla.CajaArqueoViewModel>();
        return vm;
    }

    private ViewModels.Ventanilla.CajaHistorialViewModel CrearCajaHistorialViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Ventanilla.CajaHistorialViewModel>();
        if (_parametroNavegacion is ViewModels.Ventanilla.TurnoCajaParams p) vm.SeleccionarDesdeAviso(p.TurnoId);
        return vm;
    }

    private ViewModels.Contabilidad.LibroDiarioViewModel CrearLibroDiarioViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Contabilidad.LibroDiarioViewModel>();
        return vm;
    }

    private ViewModels.Contabilidad.BalanceViewModel CrearBalanceViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Contabilidad.BalanceViewModel>();
        return vm;
    }

    private ViewModels.Contabilidad.AsientoManualViewModel CrearAsientoManualViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Contabilidad.AsientoManualViewModel>();
        return vm;
    }

    private ViewModels.Contabilidad.PeriodoContableViewModel CrearPeriodoContableViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Contabilidad.PeriodoContableViewModel>();
        if (_parametroNavegacion is Guid sucursalId) vm.SucursalId = sucursalId;
        return vm;
    }

    private ViewModels.Contabilidad.CierresContablesViewModel CrearCierresContablesViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Contabilidad.CierresContablesViewModel>();
        if (_parametroNavegacion is Guid sucursalId) vm.SucursalId = sucursalId;
        return vm;
    }

    private ViewModels.Contabilidad.PlanCuentasViewModel CrearPlanCuentasViewModel()
    {
        var vm = _viewModelFactory.Crear<ViewModels.Contabilidad.PlanCuentasViewModel>();
        return vm;
    }

    private ConfiguracionCajasViewModel ObtenerConfigCajasViewModel()
    {
        var vm = _viewModelFactory.Crear<ConfiguracionCajasViewModel>();
        return vm;
    }

    private ConfiguracionCatalogosViewModel ObtenerConfigCatalogosViewModel(int tabIndex)
    {
        var vm = _viewModelFactory.Crear<ConfiguracionCatalogosViewModel>();
        vm.ActivarTab(tabIndex);
        return vm;
    }
}
