using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Material.Icons;
using MediatR;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Inicio;
using SICAFIN.Desktop.Controls.Charts;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Services;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Desktop.ViewModels.Inicio;

/// <summary>
/// Alerta operativa del Home: título, detalle, icono y acción de navegación.
/// </summary>
public sealed record AlertaOperativa(
    string Titulo,
    string Detalle,
    MaterialIconKind Icono,
    string AccionTexto,
    System.Windows.Input.ICommand Accion);

/// <summary>
/// Portada del sistema (equivale al home de bienvenida de Mifos):
/// saludo al usuario, estado del turno de caja, mora resumida y accesos rápidos.
/// Solo lectura de consultas existentes; la navegación usa rutas registradas.
/// </summary>
public sealed partial class InicioViewModel : ViewModelBase
{
    private readonly SesionActual _sesion;
    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
    {
        var revision = _revisionConsulta;
        return SolicitudVigente.EnviarAsync(_mediador, solicitud, _sesion, () => revision == _revisionConsulta, TokenVida, ct);
    }

    private readonly IMediator _mediador;
    private readonly NavigationStore _navigationStore;
    private readonly IFechaOperativa _fecha;
    private DateOnly _hoy;
    private IReadOnlyList<GrupoSociosInicioDto> _gruposSocios = [];
    private IReadOnlyList<FilaCarteraDto> _filasMora = [];
    private Dictionary<DateOnly, (decimal Ingresos, decimal Egresos)> _flujoPorDia = [];
    private bool _sincronizandoPeriodo;
    private int _revisionConsulta;
    private CancellationTokenSource? _consultaEnCurso;
    public DatosComplementariosInicio Complementarios { get; } = new();

    [ObservableProperty]
    private string _nombreUsuario = string.Empty;

    [ObservableProperty]
    private string _rolUsuario = string.Empty;

    [ObservableProperty]
    private string _fechaActual = string.Empty;

    [ObservableProperty]
    private TurnoCajaDto? _turnoActivo;

    [ObservableProperty]
    private int _creditosEnMora;

    public bool UsaPeriodoPersonalizado => PresetSeleccionado == "Personalizado";

    public string[] PresetsFiltro { get; } =
    [
        "Últimos 30 días",
        "Últimos 90 días",
        "Año actual",
        "Todo",
        "Personalizado",
    ];

    [ObservableProperty]
    private string _presetSeleccionado = "Últimos 90 días";

    [ObservableProperty]
    private string _periodoAplicado = string.Empty;

    internal string PeriodoDatosFlujo { get; private set; } = string.Empty;

    [ObservableProperty]
    private DateTime? _desde;

    [ObservableProperty]
    private DateTime? _hasta;

    [ObservableProperty]
    private string _sociosActivos = "0";

    [ObservableProperty]
    private string? _sociosActivosTendencia;

    [ObservableProperty]
    private string _sociosActivosTendenciaKind = "neutra";

    [ObservableProperty]
    private string _altasPeriodo = "0";

    [ObservableProperty]
    private string? _altasTendencia;

    [ObservableProperty]
    private string _altasTendenciaKind = "neutra";

    [ObservableProperty]
    private string _pendientes = "0";

    [ObservableProperty]
    private string? _pendientesTendencia;

    [ObservableProperty]
    private string _pendientesTendenciaKind = "neutra";

    [ObservableProperty]
    private string _carteraRiesgo = "$0";

    [ObservableProperty]
    private string _carteraRiesgoSub = "Sin atrasos";

    [ObservableProperty]
    private string _creditosMora = "0";

    [ObservableProperty]
    private string _creditosMoraSub = "Al día";

    [ObservableProperty]
    private string _diasMoraProm = "—";

    [ObservableProperty]
    private string _diasMoraPromSub = "Sin atrasos";

    [ObservableProperty]
    private string _sociosEnMora = "0 %";

    [ObservableProperty]
    private string _sociosEnMoraSub = "Sin atrasos";

    [ObservableProperty]
    private DatoGrafico[] _puntosAltas = [];

    [ObservableProperty]
    private double _maxAltas = 1;

    [ObservableProperty]
    private PuntoFlujoComparativo[] _flujoComparativo = [];

    [ObservableProperty]
    private string _agrupacionFlujo = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarNotaFlujo))]
    private bool _mostrarFlujo;

    [ObservableProperty]
    private string _notaCoberturaFlujo = "Información de caja no disponible.";

    [ObservableProperty]
    private string _flujoIngresos = "$0";

    [ObservableProperty]
    private string _flujoEgresos = "$0";

    [ObservableProperty]
    private string _flujoNeto = "$0";

    [ObservableProperty]
    private bool _tieneFlujo;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayAlertas))]
    private AlertaOperativa[] _alertas = [];

    [ObservableProperty]
    private bool _todoAlDia = true;

    [ObservableProperty]
    private DatoGrafico[] _segmentosSocios = [];

    [ObservableProperty]
    private string _totalSociosTablero = "0";

    [ObservableProperty]
    private DatoGrafico[] _barrasMora = [];

    [ObservableProperty]
    private double _maxMora = 1;

    [ObservableProperty]
    private string _totalMoraTablero = "$0";

    public string Saludo => string.IsNullOrWhiteSpace(NombreUsuario)
        ? "Bienvenido a SICAFIN"
        : $"Bienvenido, {NombreUsuario}";

    public string TurnoTexto => TurnoActivo is null
        ? "Sin turno de caja abierto"
        : $"Turno abierto · {TurnoActivo.OperadorUsuario}";

    public string TurnoBadgeKind => TurnoActivo is null ? "active" : "success";

    public string TurnoKpi => TurnoActivo is null ? "Cerrado" : "Abierto";

    public string TurnoKpiDetalle => TurnoActivo is null
        ? "Abra un turno para operar"
        : $"{TurnoActivo.OperadorUsuario}";

    public string SaldoTurnoActual => TurnoActivo is null
        ? "Sin turno abierto"
        : $"${TurnoActivo.SaldoSistema.ToString("N2", CultureInfo.InvariantCulture)}";

    public string MoraTexto => CreditosEnMora == 0
        ? "Sin cuotas atrasadas"
        : $"{CreditosEnMora} con cuotas atrasadas";

    public string MoraBadgeKind => CreditosEnMora == 0 ? "success" : "error";

    public string SociosMoraCantidad => _filasMora.Select(f => f.ClienteId).Distinct().Count().ToString("N0", CultureInfo.InvariantCulture);
    public string ResumenMora => CreditosEnMora == 0
        ? "No hay créditos con cuotas atrasadas."
        : $"{CreditosEnMora} {(CreditosEnMora == 1 ? "crédito" : "créditos")} con atraso · {CarteraRiesgo} de deuda total.";
    public string ResumenAltas => $"{AltasPeriodo} altas en el período seleccionado.";
    public string ResumenTurno => TurnoActivo is null ? "Su usuario no tiene un turno abierto asignado. Otras cajas pueden estar ocupadas por sus operadores." : $"Turno de caja del operador {TurnoActivo.OperadorUsuario}, abierto por {TurnoActivo.AbiertoPor}.";
    public string ResumenAlertas => Alertas.Length == 1 ? "1 aviso operativo" : $"{Alertas.Length} avisos operativos";
    public string Recomendacion => CreditosEnMora > 0
        ? "Revise los créditos atrasados y dé seguimiento a su cobranza."
        : "Mantenga actualizada la información de socios y caja.";

    public InicioViewModel(IMediator mediador, NavigationStore navigationStore, IFechaOperativa fecha, SesionActual sesion)
    {
        BusyMessage = "Cargando inicio...";
        _sesion = sesion;
        _observadorSesion = new ObservadorSesion(sesion, CambiarSesion);
        ActualizarBloques();
        _navigationStore = navigationStore;
        _mediador = mediador;
        _fecha = fecha;
        _hoy = fecha.Hoy;
        FechaActual = FormatoFecha.Larga(_hoy);
        IniciarCarga(CargarAsync, _navigationStore.MostrarErrorInesperado);
    }

    public void Inicializar(string nombreUsuario, string rolUsuario)
    {
        NombreUsuario = nombreUsuario;
        RolUsuario = rolUsuario;
        OnPropertyChanged(nameof(Saludo));
    }

    partial void OnNombreUsuarioChanged(string value) => OnPropertyChanged(nameof(Saludo));
    partial void OnTurnoActivoChanged(TurnoCajaDto? value)
    {
        OnPropertyChanged(nameof(TurnoTexto));
        OnPropertyChanged(nameof(TurnoBadgeKind));
        OnPropertyChanged(nameof(TurnoKpi));
        OnPropertyChanged(nameof(TurnoKpiDetalle));
        OnPropertyChanged(nameof(SaldoTurnoActual));
        OnPropertyChanged(nameof(ResumenTurno));
        OnPropertyChanged(nameof(HayAvisoCierreTurno));
    }
    partial void OnCreditosEnMoraChanged(int value)
    {
        OnPropertyChanged(nameof(MoraTexto));
        OnPropertyChanged(nameof(MoraBadgeKind));
        OnPropertyChanged(nameof(ResumenMora));
        OnPropertyChanged(nameof(Recomendacion));
    }

    [RelayCommand]
    private void IrVentanilla() => Navegar(Rutas.TurnoCaja);

    [RelayCommand]
    private void IrCobro() => Navegar(Rutas.CobroCredito);

    [RelayCommand]
    private void IrSolicitud() => Navegar(Rutas.SolicitudCredito);

    [RelayCommand]
    private void IrCartera() => Navegar(Rutas.CarteraCredito);

    [RelayCommand]
    private void IrPadron() => Navegar(Rutas.PadronClientes);

    [RelayCommand]
    private async Task RecargarAsync(CancellationToken ct)
    {
        await CargarAsync(ct);
    }

    partial void OnPresetSeleccionadoChanged(string value)
    {
        OnPropertyChanged(nameof(UsaPeriodoPersonalizado));
        if (_sincronizandoPeriodo)
        {
            return;
        }

        _sincronizandoPeriodo = true;
        try
        {
            if (value != "Personalizado")
            {
                Desde = null;
                Hasta = null;
            }
        }
        finally
        {
            _sincronizandoPeriodo = false;
        }

        AplicarPeriodo();
    }

    partial void OnDesdeChanged(DateTime? value) => AlCambiarFechaManual();

    partial void OnHastaChanged(DateTime? value) => AlCambiarFechaManual();

    private void AlCambiarFechaManual()
    {
        if (_sincronizandoPeriodo)
        {
            return;
        }

        _sincronizandoPeriodo = true;
        try
        {
            if (Desde is not null || Hasta is not null)
            {
                PresetSeleccionado = "Personalizado";
            }
        }
        finally
        {
            _sincronizandoPeriodo = false;
        }

        AplicarPeriodo();
    }

    [ObservableProperty] private bool _desdeInvalida;
    [ObservableProperty] private bool _hastaInvalida;

}
