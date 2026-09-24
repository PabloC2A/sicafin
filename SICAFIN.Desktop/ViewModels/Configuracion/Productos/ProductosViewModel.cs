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
    private readonly NavigationStore _navigationStore = null!;

    // --- Control de Pestañas (0 = Crédito, 1 = Ahorro, 2 = Aporte) ---
    [ObservableProperty]
    private int _selectedTabIndex;

    // --- Estado de Alertas ---
    [ObservableProperty]
    private string? _error;

    [ObservableProperty]
    private string? _aviso;

    public ProductosViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore)
    {
        BusyMessage = "Cargando catálogo de productos...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        if (_mediador != null)
        {
            _ = InicializarCatalogosProductosAsync(CancellationToken.None);
        }
    }

    public ProductosViewModel() : this(
        null!,
        null!,
        null!) { }

    public void ActivarTab(int tabIndex)
    {
        SelectedTabIndex = tabIndex;
        Error = null;
        Aviso = null;
    }

    private async Task InicializarCatalogosProductosAsync(CancellationToken ct)
    {
        await CargarProductosCreditoAsync(ct);
        await CargarProductosAhorroAsync(ct);
        await CargarProductosAporteAsync(ct);
    }
}
