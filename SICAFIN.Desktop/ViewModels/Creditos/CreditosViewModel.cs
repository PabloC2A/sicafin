using System;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Reporting;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Creditos;

/// <summary>
/// Módulo integral de Créditos / Préstamos (Colocaciones).
/// Estructurado con clases parciales (partial class) para mantener archivos compactos y legibles.
/// </summary>
public sealed partial class CreditosViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private readonly IServicioReportes _reportes = null!;
    private NavigationStore? _navigationStore;

    // --- Control de Modos de la Pantalla ---
    [ObservableProperty]
    private bool _mostrarFichaCredito = true;

    [ObservableProperty]
    private bool _mostrarSolicitud;

    [ObservableProperty]
    private bool _mostrarCobranza;

    [ObservableProperty]
    private bool _mostrarAprobacion;

    [ObservableProperty]
    private bool _mostrarCarteraReestructura;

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
    public CreditosViewModel(IMediator mediador, SesionActual sesion, IServicioReportes reportes)
    {
        _mediador = mediador;
        _sesion = sesion;
        _reportes = reportes;

        if (_mediador != null)
        {
            _ = InicializarCatalogosCreditoAsync(CancellationToken.None);
        }
    }

    public CreditosViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<SesionActual>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<IServicioReportes>()! : null!) { }

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        _navigationStore = navigationStore;
    }

    public void ActivarModo(int modo)
    {
        MostrarFichaCredito = (modo == 0);
        MostrarSolicitud = (modo == 1);
        MostrarCobranza = (modo == 2);
        MostrarAprobacion = (modo == 3);
        MostrarCarteraReestructura = (modo == 4);

        Error = null;
        Aviso = null;
    }

    // --- Comandos de Navegación Rápida ---
    [RelayCommand]
    public void IrAConsulta() => ActivarModo(0);

    [RelayCommand]
    public void IrASolicitud()
    {
        ActivarModo(1);
        _ = CargarProductosCreditoAsync(CancellationToken.None);
    }

    [RelayCommand]
    public void IrACobranza()
    {
        ActivarModo(2);
        _ = PrepararCobranzaAsync(CancellationToken.None);
    }

    [RelayCommand]
    public void IrAAprobacion()
    {
        ActivarModo(3);
        _ = CargarBandejaAprobacionAsync(CancellationToken.None);
    }

    [RelayCommand]
    public void IrACarteraReestructura()
    {
        ActivarModo(4);
        _ = CargarCarteraVencidaAsync(CancellationToken.None);
    }

    private async Task InicializarCatalogosCreditoAsync(CancellationToken ct)
    {
        await CargarProductosCreditoAsync(ct);
        await CargarMediosYTurnosAsync(ct);
    }
}
