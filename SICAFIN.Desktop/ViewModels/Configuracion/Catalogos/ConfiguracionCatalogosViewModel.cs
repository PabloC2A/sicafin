using System;
using System.Collections.ObjectModel;
using System.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Catalogos;

public sealed partial class ConfiguracionCatalogosViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private NavigationStore? _navigationStore;

    // Tabs: 0=Medios/Cargos, 1=Calendario, 2=Riesgo/Mora, 3=Procesos
    [ObservableProperty] private int _selectedTabIndex;
    [ObservableProperty] private bool _ocupado;
    [ObservableProperty] private string _mensajeCarga = "Cargando catalogo...";
    public bool IsBusy => Ocupado;
    public string BusyMessage => MensajeCarga;

    // ---- Medios de Pago ----
    public ObservableCollection<MedioPagoDto> MediosPago { get; } = [];
    [ObservableProperty] private string _nombreMedioPago = string.Empty;
    [ObservableProperty] private string? _descripcionMedioPago;
    [ObservableProperty] private bool _esEfectivo;

    // ---- Cargos ----
    public ObservableCollection<CargoDto> Cargos { get; } = [];
    [ObservableProperty] private bool _esEdicionCargo;
    private Guid _cargoIdEdicion;
    [ObservableProperty] private string _nombreCargo = string.Empty;
    [ObservableProperty] private string? _descripcionCargo;
    [ObservableProperty] private decimal? _montoCargo;
    [ObservableProperty] private string _aplicaCargoA = "Cliente";
    [ObservableProperty] private string _momentoCargo = "Manual";
    [ObservableProperty] private bool _esMultaCargo;
    public string[] AplicaCargoOpciones { get; } = ["Cliente", "Ahorro", "Credito"];
    public string[] MomentoCargoOpciones { get; } = ["Inscripcion", "Manual", "Mora"];

    // ---- Feriados ----
    public ObservableCollection<FeriadoDto> Feriados { get; } = [];
    [ObservableProperty] private string _nombreFeriado = string.Empty;
    [ObservableProperty] private DateTime? _fechaFeriadoDesde = DateTime.Today;
    [ObservableProperty] private DateTime? _fechaFeriadoHasta = DateTime.Today;

    // ---- Canastas/Rangos de Mora ----
    public ObservableCollection<CanastaMoraDto> CanastasMora { get; } = [];
    public ObservableCollection<RangoMoraDto> RangosMora { get; } = [];

    // ---- Procesos Programados ----
    public ObservableCollection<ProcesoProgramadoDto> Procesos { get; } = [];

    public ConfiguracionCatalogosViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
        if (_mediador != null)
            _ = InicializarTodosAsync(CancellationToken.None);
    }

    public ConfiguracionCatalogosViewModel() : this(
        App.Servicios?.GetService<IMediator>()!,
        App.Servicios?.GetService<SesionActual>()!) { }

    public void SetNavigationStore(NavigationStore ns) => _navigationStore = ns;

    public void ActivarTab(int tab) => SelectedTabIndex = tab;

    [RelayCommand]
    public void CancelarDialogo() => _navigationStore?.CloseModal();

    private async Task InicializarTodosAsync(CancellationToken ct)
    {
        await CargarMediosCargosAsync(ct);
        await CargarFeriadosAsync(ct);
        await CargarCanastasMoraAsync(ct);
        await CargarProcesosAsync(ct);
    }
}
