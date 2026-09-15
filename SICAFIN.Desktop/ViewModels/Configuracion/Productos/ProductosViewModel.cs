using System;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Productos;

/// <summary>
/// Módulo de Configuración — Catálogo de Productos Financieros.
/// Permite gestionar las líneas de crédito, productos de ahorro y certificados de aporte.
/// </summary>
public sealed partial class ProductosViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private NavigationStore? _navigationStore;

    // --- Control de Pestañas (0 = Crédito, 1 = Ahorro, 2 = Aporte) ---
    [ObservableProperty]
    private int _selectedTabIndex;

    // --- Estado de Carga y Alertas (IBusyState) ---
    [ObservableProperty]
    private bool _ocupado;

    [ObservableProperty]
    private string _mensajeCarga = "Cargando catálogo de productos...";

    [ObservableProperty]
    private string? _error;

    [ObservableProperty]
    private string? _aviso;

    public bool IsBusy => Ocupado;
    public string BusyMessage => MensajeCarga;

    public ProductosViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
        if (_mediador != null)
        {
            _ = InicializarCatalogosProductosAsync(CancellationToken.None);
        }
    }

    public ProductosViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<SesionActual>()! : null!) { }

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        _navigationStore = navigationStore;
    }

    public void ActivarTab(int tabIndex)
    {
        SelectedTabIndex = tabIndex;
        Error = null;
        Aviso = null;
    }

    [RelayCommand]
    public void IrACreditos() => ActivarTab(0);

    [RelayCommand]
    public void IrAAhorros() => ActivarTab(1);

    [RelayCommand]
    public void IrAAportes() => ActivarTab(2);

    private async Task InicializarCatalogosProductosAsync(CancellationToken ct)
    {
        await CargarProductosCreditoAsync(ct);
        await CargarProductosAhorroAsync(ct);
        await CargarProductosAporteAsync(ct);
    }
}
