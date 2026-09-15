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

namespace SICAFIN.Desktop.ViewModels.Captaciones;

/// <summary>
/// Módulo integral de Aportaciones (Certificados de Aportación de Socios y Excedentes).
/// Estructurado con clases parciales (partial class) para mantener archivos compactos y legibles.
/// </summary>
public sealed partial class AportesViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private NavigationStore? _navigationStore;

    // --- Control de Modos de la Pantalla ---
    [ObservableProperty]
    private bool _mostrarFichaAporte = true;

    [ObservableProperty]
    private bool _mostrarFormularioApertura;

    [ObservableProperty]
    private bool _mostrarCompraCertificados;

    [ObservableProperty]
    private bool _mostrarLiquidacionCierre;

    [ObservableProperty]
    private bool _mostrarExcedentes;

    // --- Estado de Carga y Alertas (IBusyState) ---
    [ObservableProperty]
    private bool _ocupado;

    [ObservableProperty]
    private string _mensajeCarga = "Cargando...";

    [ObservableProperty]
    private string? _error;

    [ObservableProperty]
    private string? _aviso;

    public bool IsBusy => Ocupado;
    public string BusyMessage => MensajeCarga;

    // --- Constructores ---
    public AportesViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;

        if (_mediador != null)
        {
            _ = InicializarCatalogosAportesAsync(CancellationToken.None);
        }
    }

    public AportesViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<SesionActual>()! : null!) { }

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        _navigationStore = navigationStore;
    }

    public void ActivarModo(int modo)
    {
        MostrarFichaAporte = (modo == 0);
        MostrarFormularioApertura = (modo == 1);
        MostrarCompraCertificados = (modo == 2);
        MostrarLiquidacionCierre = (modo == 3);
        MostrarExcedentes = (modo == 4);

        Error = null;
        Aviso = null;
    }

    // --- Comandos de Navegación entre Modos ---
    [RelayCommand]
    public void IrAConsulta() => ActivarModo(0);

    [RelayCommand]
    public void IrAApertura()
    {
        ActivarModo(1);
        _ = CargarProductosAporteAsync(CancellationToken.None);
    }

    [RelayCommand]
    public void IrACompra()
    {
        ActivarModo(2);
        _ = CargarMediosYTurnoAsync(CancellationToken.None);
    }

    [RelayCommand]
    public void IrACierre()
    {
        ActivarModo(3);
        _ = CargarMediosYTurnoAsync(CancellationToken.None);
    }

    [RelayCommand]
    public void IrAExcedentes()
    {
        ActivarModo(4);
        _ = CargarCuentasConExcedenteAsync(CancellationToken.None);
    }

    private async Task InicializarCatalogosAportesAsync(CancellationToken ct)
    {
        await CargarProductosAporteAsync(ct);
        await CargarMediosYTurnoAsync(ct);
    }
}
