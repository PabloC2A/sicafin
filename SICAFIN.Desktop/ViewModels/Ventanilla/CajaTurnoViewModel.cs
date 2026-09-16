using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Personal.Dtos;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Ventanilla;

/// <summary>
/// Módulo Financiero — Ventanilla / Turno de Caja.
/// Estado base, modos, catalogos y navegacion entre tabs.
/// </summary>
public sealed partial class CajaTurnoViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private NavigationStore? _navigationStore;

    [ObservableProperty] private int _selectedTabIndex;
    [ObservableProperty] private bool _ocupado;
    [ObservableProperty] private string _mensajeCarga = "Cargando datos de ventanilla...";
    [ObservableProperty] private string? _error;
    [ObservableProperty] private string? _aviso;

    public bool IsBusy => Ocupado;
    public string BusyMessage => MensajeCarga;

    public ObservableCollection<CajaDto> Cajas { get; } = [];
    public ObservableCollection<PersonalDto> Personal { get; } = [];

    [ObservableProperty] private TurnoCajaDto? _turnoAbierto;
    public bool HayTurnoAbierto => TurnoAbierto is not null;
    public bool NoHayTurnoAbierto => TurnoAbierto is null;

    [ObservableProperty] private Guid _cajaSeleccionadaId;
    [ObservableProperty] private Guid _cajeroSeleccionadoId;
    [ObservableProperty] private decimal _fondoInicial;
    [ObservableProperty] private string _tipoMovimiento = "Ingreso";
    [ObservableProperty] private decimal _montoMovimiento;
    [ObservableProperty] private string? _descripcionMovimiento;
    [ObservableProperty] private decimal _conteoFisico;

    public decimal DiferenciaArqueo => (TurnoAbierto?.SaldoSistema ?? 0m) - ConteoFisico;

    public ObservableCollection<TurnoCajaDto> HistorialTurnos { get; } = [];

    public CajaTurnoViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
        if (_mediador != null)
            _ = InicializarAsync(CancellationToken.None);
    }

    public CajaTurnoViewModel() : this(
        App.Servicios?.GetService<IMediator>()!,
        App.Servicios?.GetService<SesionActual>()!) { }

    public void SetNavigationStore(NavigationStore ns) => _navigationStore = ns;

    public void ActivarTab(int tab) { SelectedTabIndex = tab; Error = null; Aviso = null; }

    [RelayCommand] public void IrAApertura() => ActivarTab(0);
    [RelayCommand] public void IrAMovimientos() => ActivarTab(1);
    [RelayCommand] public void IrAArqueo() => ActivarTab(2);
    [RelayCommand] public void IrAHistorial() { ActivarTab(3); _ = CargarHistorialAsync(CancellationToken.None); }

    partial void OnConteoFisicoChanged(decimal value) => OnPropertyChanged(nameof(DiferenciaArqueo));
    partial void OnTurnoAbiertoChanged(TurnoCajaDto? value)
    {
        OnPropertyChanged(nameof(HayTurnoAbierto));
        OnPropertyChanged(nameof(NoHayTurnoAbierto));
        OnPropertyChanged(nameof(DiferenciaArqueo));
    }

    private async Task InicializarAsync(CancellationToken ct)
    {
        await CargarCatalogosAsync(ct);
        await RefrescarTurnoActivoAsync(ct);
    }
}
