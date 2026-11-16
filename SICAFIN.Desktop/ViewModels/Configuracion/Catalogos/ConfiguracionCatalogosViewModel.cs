using System.Threading.Tasks;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Presentation.Pagination;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Catalogos;

public sealed partial class ConfiguracionCatalogosViewModel : ViewModelBase
{

    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
    {
        var modal = _navigationStore.CurrentModalViewModel;
        var vigilarModal = modal is null || modal is CatalogoDialogViewModel d && ReferenceEquals(d.Padre, this);
        return SolicitudVigente.EnviarAsync(
            _mediador, solicitud, _sesion,
            () => !vigilarModal || ReferenceEquals(modal, _navigationStore.CurrentModalViewModel), TokenVida, ct);
    }

    protected override void AlDesactivar() => LimpiarPropiedadServicioSensible();

    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;
    private readonly IDialogService _dialogos;
    private readonly IFechaOperativa _fecha;

    // Secciones: 0=Medios, 1=Calendario, 2=Riesgo, 3=Procesos, 4=Cargos, 5=Financieros, 6=Servicios, 7=General
    [ObservableProperty] private int _selectedTabIndex;

    public bool EsMedios => SelectedTabIndex == 0;
    public bool EsCalendario => SelectedTabIndex == 1;
    public bool HayCanastasMora => CanastasMora.Count > 0;
    public bool HayRangosMora => RangosMora.Count > 0;
    public bool EsRiesgo => SelectedTabIndex == 2;
    public bool EsProcesos => SelectedTabIndex == 3;
    public bool EsCargos => SelectedTabIndex == 4;
    public bool EsFinancieros => SelectedTabIndex == 5;
    public bool EsServicios => SelectedTabIndex == 6;
    public bool EsConfiguracionGeneral => SelectedTabIndex == 7;
    public bool MuestraBusqueda => SelectedTabIndex is 0 or 1 or 3 or 4;
    public string TituloListado => SelectedTabIndex switch
    {
        1 => "Calendario y feriados", 2 => "Riesgo y atrasos",
        3 => "Procesos y cierre operativo", 4 => "Cargos", 5 => "Catálogos financieros", 6 => "Servicios externos", 7 => "Configuración general", _ => "Formas de pago"
    };
    public string BreadcrumbListado => "Inicio › Administración › " + (EsCargos ? "Productos" : "Sistema") + " › " + TituloListado;
    public string DescripcionListado => SelectedTabIndex switch
    {
        1 => "Feriados utilizados en el calendario operativo",
        2 => "Tramos de atraso y porcentajes de provisión",
        3 => "Programación, historial de ejecuciones y procesos financieros",
        4 => "Cargos aplicables a socios, ahorros y créditos", 5 => "Monedas, fondos y grupos tributarios institucionales", 6 => "Conexiones con almacenamiento, mensajería y correo", 7 => "Parámetros institucionales que afectan la operación del sistema",
        _ => "Medios disponibles para registrar pagos"
    };
    partial void OnSelectedTabIndexChanged(int value)
    {
        OnPropertyChanged(nameof(EsMedios)); OnPropertyChanged(nameof(EsCalendario));
        OnPropertyChanged(nameof(EsRiesgo)); OnPropertyChanged(nameof(EsProcesos)); OnPropertyChanged(nameof(EsCargos));
        OnPropertyChanged(nameof(EsFinancieros));
        OnPropertyChanged(nameof(EsServicios));
        OnPropertyChanged(nameof(EsConfiguracionGeneral));
        OnPropertyChanged(nameof(MuestraBusqueda));
        OnPropertyChanged(nameof(TituloListado)); OnPropertyChanged(nameof(BreadcrumbListado)); OnPropertyChanged(nameof(DescripcionListado));
    }
    [RelayCommand]
    private void NavegarRuta(string text) => _navigationStore.SolicitarNavegacion(text switch
    {
        "Inicio" => Rutas.Inicio, "Administración" => Rutas.Administracion,
        "Productos" => Rutas.Productos, _ => Rutas.Sistema
    });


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
    [ObservableProperty] private string _tipoCalculoCargo = "Fijo";
    [ObservableProperty] private decimal? _mesCobroCargo;
    [ObservableProperty] private decimal? _diaCobroCargo;
    [ObservableProperty] private decimal? _intervaloCargo;
    [ObservableProperty] private bool _usarCuentaIngresoCargo;
    [ObservableProperty] private CuentaDto? _cuentaIngresoCargoSeleccionada;
    public ObservableCollection<CuentaDto> CuentasIngresoCargo { get; } = [];
    public IEnumerable<CuentaDto> CuentasIngresoCargoVisibles => EsMultaCargo
        ? CuentasIngresoCargo.Where(c => c.Tipo == "Ingresos")
        : CuentasIngresoCargo;
    public string[] AplicaCargoOpciones { get; } = ["Cliente", "Ahorro", "Credito"];
    public string[] MomentoCargoOpciones => AplicaCargoA == "Ahorro"
        ? ["Manual", "ActivacionCuenta", "Retiro", "FechaEspecifica", "Anual", "Mensual", "Semanal", "CierreCuenta", "SinActividad", "Sobregiro"]
        : ["Inscripcion", "Manual", "Mora"];
    public string[] TipoCalculoCargoOpciones { get; } = ["Fijo", "PorcentajeDelMonto"];
    public bool EsCargoAhorro => AplicaCargoA == "Ahorro";
    public bool PuedeEditarDefinicionCargo => !EsEdicionCargo;
    public bool MuestraTipoCalculoCargo => EsCargoAhorro && MomentoCargo is "Retiro" or "SinActividad";
    public bool MuestraMesCobroCargo => EsCargoAhorro && MomentoCargo is "Anual" or "Mensual";
    public bool MuestraDiaCobroCargo => EsCargoAhorro && MomentoCargo is "Anual" or "Mensual";
    public bool MuestraIntervaloCargo => EsCargoAhorro && MomentoCargo is "Mensual" or "Semanal";
    public string EtiquetaMontoCargo => TipoCalculoCargo == "PorcentajeDelMonto" ? "Porcentaje" : "Monto";
    public string SimboloMontoCargo => TipoCalculoCargo == "PorcentajeDelMonto" ? "%" : "$";

    // ---- Feriados ----
    public ObservableCollection<FeriadoDto> Feriados { get; } = [];
    [ObservableProperty] private string _nombreFeriado = string.Empty;
    [ObservableProperty] private DateTime? _fechaFeriadoDesde;
    [ObservableProperty] private DateTime? _fechaFeriadoHasta;
    [ObservableProperty] private bool _calendarioLunes = true;
    [ObservableProperty] private bool _calendarioMartes = true;
    [ObservableProperty] private bool _calendarioMiercoles = true;
    [ObservableProperty] private bool _calendarioJueves = true;
    [ObservableProperty] private bool _calendarioViernes = true;
    [ObservableProperty] private bool _calendarioSabado;
    [ObservableProperty] private bool _calendarioDomingo;
    [ObservableProperty] private bool _trasladaVencimiento = true;
    public bool HayDiaLaborable => CalendarioLunes || CalendarioMartes || CalendarioMiercoles ||
        CalendarioJueves || CalendarioViernes || CalendarioSabado || CalendarioDomingo;

    // ---- Canastas/Rangos de Mora ----
    public ObservableCollection<CanastaMoraDto> CanastasMora { get; } = [];
    public ObservableCollection<RangoMoraDto> RangosMora { get; } = [];
    [ObservableProperty] private string _codigoCanasta = string.Empty;
    [ObservableProperty] private string _nombreCanasta = string.Empty;
    [ObservableProperty] private string? _descripcionCanasta;
    [ObservableProperty] private decimal? _ordenCanasta;
    [ObservableProperty] private string _codigoRango = string.Empty;
    [ObservableProperty] private string _nombreRango = string.Empty;
    [ObservableProperty] private decimal? _diasDesdeRango;
    [ObservableProperty] private decimal? _diasHastaRango;
    [ObservableProperty] private decimal? _provisionRango;
    [ObservableProperty] private CanastaMoraDto? _canastaRangoSeleccionada;
    [ObservableProperty] private bool _esEdicionProvision;
    private Guid _rangoIdEdicion;

    // ---- Procesos Programados ----
    public ObservableCollection<ProcesoProgramadoDto> Procesos { get; } = [];
    [ObservableProperty] private bool _esEdicionProceso;
    private Guid _procesoIdEdicion;
    [ObservableProperty] private string _nombreProceso = string.Empty;
    [ObservableProperty] private string? _descripcionProceso;
    [ObservableProperty] private string _expresionCronProceso = string.Empty;
    [ObservableProperty] private DateTime? _proximaEjecucionProceso;
    private TimeSpan _horaProximaEjecucionProceso;
    [ObservableProperty] private bool _procesoActivo = true;

    // ---- Catálogos financieros ----
    public ObservableCollection<MonedaDto> Monedas { get; } = [];
    public ObservableCollection<FondoDto> Fondos { get; } = [];
    public ObservableCollection<GrupoImpuestoDto> GruposImpuestos { get; } = [];
    public bool HayMonedas => Monedas.Count > 0;
    public bool HayFondos => Fondos.Count > 0;
    public bool HayGruposImpuestos => GruposImpuestos.Count > 0;
    [ObservableProperty] private string _codigoMoneda = string.Empty;
    [ObservableProperty] private string _nombreMoneda = string.Empty;
    [ObservableProperty] private decimal? _decimalesMoneda = 2;
    [ObservableProperty] private decimal? _multiploMoneda = 0.01m;
    [ObservableProperty] private string _nombreFondo = string.Empty;
    [ObservableProperty] private string? _descripcionFondo;
    [ObservableProperty] private string _nombreGrupoImpuesto = string.Empty;
    [ObservableProperty] private string? _descripcionGrupoImpuesto;
    public ObservableCollection<CuentaDto> CuentasImpuesto { get; } = [];
    [ObservableProperty] private bool _esCambioTarifa;
    [ObservableProperty] private string _nombreTarifaImpuesto = string.Empty;
    [ObservableProperty] private decimal? _porcentajeTarifaImpuesto;
    [ObservableProperty] private DateTime? _vigenteDesdeTarifa;
    [ObservableProperty] private DateTime? _vigenteHastaTarifa;
    [ObservableProperty] private CuentaDto? _cuentaDebeTarifa;
    [ObservableProperty] private CuentaDto? _cuentaHaberTarifa;
    [ObservableProperty] private string _grupoTarifaNombre = string.Empty;
    private Guid _grupoTarifaId;

    // ---- Servicios externos ----
    public ObservableCollection<ServicioExternoDto> ServiciosExternos { get; } = [];
    public bool HayServiciosExternos => ServiciosExternos.Count > 0;
    [ObservableProperty] private bool _esEdicionServicio;
    private Guid _servicioIdEdicion;
    [ObservableProperty] private string _nombreServicio = string.Empty;
    [ObservableProperty] private string _tipoServicio = "Otro";
    [ObservableProperty] private string _endpointServicio = string.Empty;
    [ObservableProperty] private string? _parametrosServicio;
    [ObservableProperty] private bool _servicioHabilitado = true;
    public string[] TiposServicio { get; } = ["Almacenamiento", "Mensajeria", "Correo", "Otro"];
    [ObservableProperty] private string _clavePropiedadServicio = string.Empty;
    [ObservableProperty] private string _valorPropiedadServicio = string.Empty;
    [ObservableProperty] private bool _propiedadServicioSecreta;
    public char MascaraPropiedadServicio => PropiedadServicioSecreta ? '•' : '\0';
    [ObservableProperty] private string _servicioPropiedadNombre = string.Empty;
    private Guid _servicioPropiedadId;

    // ---- Parámetros de procesos ----
    public ObservableCollection<ParametroProcesoDto> ParametrosProcesoSeleccionado { get; } = [];

    // ---- Configuración general ----
    public ObservableCollection<ConfiguracionPresentacion> ConfiguracionesGenerales { get; } = [];
    public bool HayConfiguracionesGenerales => ConfiguracionesGenerales.Count > 0;
    [ObservableProperty] private string _claveConfiguracion = string.Empty;
    [ObservableProperty] private string _nombreConfiguracion = string.Empty;
    [ObservableProperty] private string _valorConfiguracion = string.Empty;
    [ObservableProperty] private string? _descripcionConfiguracion;
    public bool ConfiguracionEsDiasGracia => ClaveConfiguracion == "DIAS_GRACIA_MORA";
    public bool ConfiguracionEsInicioFiscal => ClaveConfiguracion == "INICIO_ANIO_FISCAL";
    [ObservableProperty] private string _procesoParametroNombre = string.Empty;
    [ObservableProperty] private string _nombreParametroProceso = string.Empty;
    [ObservableProperty] private string _valorParametroProceso = string.Empty;
    [ObservableProperty] private string? _descripcionParametroProceso;
    [ObservableProperty] private bool _esEdicionParametroProceso;
    private Guid _procesoParametroId;

    [ObservableProperty]
    private string _searchText = string.Empty;

    public PaginadorLista<MedioPagoDto> PaginadorMedios { get; } = new(8);
    public PaginadorLista<CargoDto> PaginadorCargos { get; } = new(8);
    public PaginadorLista<FeriadoDto> PaginadorFeriados { get; } = new(8);
    public PaginadorLista<ProcesoProgramadoDto> PaginadorProcesos { get; } = new(8);

    public IEnumerable<MedioPagoDto> MediosPagoVisibles => FiltrarCatalogo(
        MediosPago, m => (m.Nombre, m.Descripcion));

    public IEnumerable<CargoDto> CargosVisibles => FiltrarCatalogo(
        Cargos, c => (c.Nombre, c.Descripcion));

    public IEnumerable<FeriadoDto> FeriadosVisibles => FiltrarCatalogo(
        Feriados, f => (f.Nombre, f.Descripcion));

    public IEnumerable<ProcesoProgramadoDto> ProcesosVisibles => FiltrarCatalogo(
        Procesos, p => (p.Nombre, p.Descripcion));

    private IEnumerable<T> FiltrarCatalogo<T>(IEnumerable<T> fuente, Func<T, (string Nombre, string? Descripcion)> campos)
    {
        if (string.IsNullOrWhiteSpace(SearchText))
        {
            return fuente;
        }

        var filtro = SearchText.Trim();
        return fuente.Where(x =>
        {
            var (nombre, descripcion) = campos(x);
            return nombre.Contains(filtro, StringComparison.OrdinalIgnoreCase) ||
                (descripcion ?? string.Empty).Contains(filtro, StringComparison.OrdinalIgnoreCase);
        });
    }

    public ConfiguracionCatalogosViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore, IFechaOperativa fecha, IDialogService dialogos)
    {
        BusyMessage = "Cargando catalogo...";
        _fecha = fecha;
        AnioDevengo = fecha.Hoy.Year;
        MesDevengo = fecha.Hoy.Month;
        FechaFeriadoDesde = fecha.Ahora.Date;
        FechaFeriadoHasta = fecha.Ahora.Date;
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        _dialogos = dialogos;
        CanastasMora.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HayCanastasMora));
        RangosMora.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HayRangosMora));
        MediosPago.CollectionChanged += (_, _) => NotificarFiltro();
        Cargos.CollectionChanged += (_, _) => NotificarFiltro();
        Feriados.CollectionChanged += (_, _) => NotificarFiltro();
        Procesos.CollectionChanged += (_, _) => NotificarFiltro();
        Monedas.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HayMonedas));
        Fondos.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HayFondos));
        GruposImpuestos.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HayGruposImpuestos));
        ServiciosExternos.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HayServiciosExternos));
        ConfiguracionesGenerales.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HayConfiguracionesGenerales));
        IniciarCarga(InicializarTodosAsync, _navigationStore.MostrarErrorInesperado);
    }

    partial void OnSearchTextChanged(string value)
    {
        FiltrarTablero();
        NotificarFiltro(true);
    }

    private void NotificarFiltro(bool reiniciarPagina = false)
    {
        if (reiniciarPagina)
        {
            PaginadorMedios.GoToPageCommand.Execute(1);
            PaginadorCargos.GoToPageCommand.Execute(1);
            PaginadorFeriados.GoToPageCommand.Execute(1);
            PaginadorProcesos.GoToPageCommand.Execute(1);
        }
        OnPropertyChanged(nameof(MediosPagoVisibles));
        OnPropertyChanged(nameof(CargosVisibles));
        OnPropertyChanged(nameof(FeriadosVisibles));
        OnPropertyChanged(nameof(ProcesosVisibles));
        PaginadorMedios.EstablecerFuente(MediosPagoVisibles);
        PaginadorCargos.EstablecerFuente(CargosVisibles);
        PaginadorFeriados.EstablecerFuente(FeriadosVisibles);
        PaginadorProcesos.EstablecerFuente(ProcesosVisibles);
    }

    [RelayCommand]
    private void AplicarFiltro()
    {
        FiltrarTablero();
        NotificarFiltro(true);
    }

    [RelayCommand]
    private void LimpiarFiltros()
    {
        SearchText = string.Empty;
    }

    public void ActivarTab(int tab)
    {
        if (SelectedTabIndex != tab) SearchText = string.Empty;
        SelectedTabIndex = tab;
    }

    [RelayCommand]
    public void CancelarDialogo()
    {
        LimpiarPropiedadServicioSensible();
        _navigationStore.CloseModal();
    }

    private async Task InicializarTodosAsync(CancellationToken ct)
    {
        var vida = TokenVida;
        var version = _sesion.Version;
        ErrorConsulta = null;
        await CargarMediosCargosAsync(ct);
        if (vida.IsCancellationRequested || version != _sesion.Version || ct.IsCancellationRequested) return;
        await CargarFeriadosAsync(ct);
        if (vida.IsCancellationRequested || version != _sesion.Version || ct.IsCancellationRequested) return;
        await CargarCanastasMoraAsync(ct);
        if (vida.IsCancellationRequested || version != _sesion.Version || ct.IsCancellationRequested) return;
        await CargarProcesosAsync(ct);
        if (vida.IsCancellationRequested || version != _sesion.Version || ct.IsCancellationRequested) return;
        await CargarCatalogosFinancierosAsync(ct);
        if (vida.IsCancellationRequested || version != _sesion.Version || ct.IsCancellationRequested) return;
        await CargarServiciosExternosAsync(ct);
        if (vida.IsCancellationRequested || version != _sesion.Version || ct.IsCancellationRequested) return;
        await CargarConfiguracionesGeneralesAsync(ct);
        if (vida.IsCancellationRequested || version != _sesion.Version || ct.IsCancellationRequested) return;
    }
}
