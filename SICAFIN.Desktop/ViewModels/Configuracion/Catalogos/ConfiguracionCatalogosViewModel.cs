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
    [ObservableProperty] private string? _error;
    [ObservableProperty] private string? _aviso;
    public bool IsBusy => Ocupado;
    public string BusyMessage => MensajeCarga;

    // ---- Medios de Pago ----
    public ObservableCollection<MedioPagoDto> MediosPago { get; } = [];
    [ObservableProperty] private MedioPagoDto? _medioPagoSeleccionado;
    [ObservableProperty] private string _nombreMedioPago = string.Empty;
    [ObservableProperty] private string? _descripcionMedioPago;
    [ObservableProperty] private bool _esEfectivo;
    [ObservableProperty] private bool _mostrarFormMedio;

    // ---- Cargos ----
    public ObservableCollection<CargoDto> Cargos { get; } = [];
    [ObservableProperty] private CargoDto? _cargoSeleccionado;

    // ---- Feriados ----
    public ObservableCollection<FeriadoDto> Feriados { get; } = [];
    [ObservableProperty] private FeriadoDto? _feriadoSeleccionado;
    [ObservableProperty] private string _nombreFeriado = string.Empty;
    [ObservableProperty] private DateTimeOffset _fechaFeriadoDesde = DateTimeOffset.Now;
    [ObservableProperty] private DateTimeOffset _fechaFeriadoHasta = DateTimeOffset.Now;
    [ObservableProperty] private bool _mostrarFormFeriado;

    // ---- Canastas/Rangos de Mora ----
    public ObservableCollection<CanastaMoraDto> CanastasMora { get; } = [];
    public ObservableCollection<RangoMoraDto> RangosMora { get; } = [];
    [ObservableProperty] private CanastaMoraDto? _canastaSeleccionada;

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

    public void ActivarTab(int tab) { SelectedTabIndex = tab; Error = null; Aviso = null; }

    [RelayCommand] public void IrAMediosCargos() => ActivarTab(0);
    [RelayCommand] public void IrACalendario() => ActivarTab(1);
    [RelayCommand] public void IrARiesgo() => ActivarTab(2);
    [RelayCommand] public void IrAProcesos() => ActivarTab(3);

    private async Task InicializarTodosAsync(CancellationToken ct)
    {
        await CargarMediosCargosAsync(ct);
        await CargarFeriadosAsync(ct);
        await CargarCanastasMoraAsync(ct);
        await CargarProcesosAsync(ct);
    }
}
