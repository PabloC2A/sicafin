using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Desktop.Controls.Charts;
using SICAFIN.Domain.Clientes;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Home;

/// <summary>
/// Portada del sistema (equivale al home de bienvenida de Mifos):
/// saludo al usuario, estado del turno de caja, mora resumida y accesos rápidos.
/// Solo lectura de consultas existentes; la navegación usa rutas registradas.
/// </summary>
public sealed partial class HomeViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly NavigationStore _navigationStore;
    private readonly DateOnly _hoy;
    private IReadOnlyList<ClienteDto> _todosSocios = [];
    private IReadOnlyList<FilaCarteraDto> _filasMora = [];
    private bool _sincronizandoPeriodo;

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
    private string _carteraRiesgoSub = "Sin mora";

    [ObservableProperty]
    private string _creditosMora = "0";

    [ObservableProperty]
    private string _creditosMoraSub = "Al día";

    [ObservableProperty]
    private string _diasMoraProm = "—";

    [ObservableProperty]
    private string _diasMoraPromSub = "Sin mora";

    [ObservableProperty]
    private string _sociosEnMora = "0 %";

    [ObservableProperty]
    private string _sociosEnMoraSub = "Sin mora";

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
        : $"Turno abierto · {TurnoActivo.AbiertoPor}";

    public string TurnoBadgeKind => TurnoActivo is null ? "active" : "success";

    public string TurnoKpi => TurnoActivo is null ? "Cerrado" : "Abierto";

    public string TurnoKpiDetalle => TurnoActivo is null
        ? "Abra un turno para operar"
        : $"{TurnoActivo.AbiertoPor}";

    public string MoraTexto => CreditosEnMora == 0
        ? "Cartera al día, sin mora registrada"
        : $"{CreditosEnMora} crédito(s) en mora";

    public string MoraBadgeKind => CreditosEnMora == 0 ? "success" : "error";

    public HomeViewModel(IMediator mediador, NavigationStore navigationStore, IFechaOperativa fecha)
    {
        BusyMessage = "Cargando portada...";
        _navigationStore = navigationStore;
        _mediador = mediador;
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
    }
    partial void OnCreditosEnMoraChanged(int value)
    {
        OnPropertyChanged(nameof(MoraTexto));
        OnPropertyChanged(nameof(MoraBadgeKind));
    }

    [RelayCommand]
    private void IrVentanilla() => _navigationStore.SolicitarNavegacion(Rutas.TurnoCaja);

    [RelayCommand]
    private void IrCobro() => _navigationStore.SolicitarNavegacion(Rutas.CobroCredito);

    [RelayCommand]
    private void IrSolicitud() => _navigationStore.SolicitarNavegacion(Rutas.SolicitudCredito);

    [RelayCommand]
    private void IrAperturaAhorro() => _navigationStore.SolicitarNavegacion(Rutas.AperturaAhorro);

    [RelayCommand]
    private void IrReportes() => _navigationStore.SolicitarNavegacion(Rutas.Reportes);

    [RelayCommand]
    private void IrCartera() => _navigationStore.SolicitarNavegacion(Rutas.CarteraCredito);

    [RelayCommand]
    private async Task RecargarAsync(CancellationToken ct)
    {
        await CargarAsync(ct);
    }

    partial void OnPresetSeleccionadoChanged(string value)
    {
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

    private async Task CargarAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var turnos = await _mediador.Send(new ObtenerTurnoDelOperador(), ct);
            if (turnos.EsExitoso)
                TurnoActivo = turnos.Valor;

            var mora = await _mediador.Send(new ListarCarteraVencida(), ct);
            _filasMora = mora.EsExitoso ? mora.Valor : [];
            CreditosEnMora = _filasMora.Count;

            var socios = await _mediador.Send(new ListarClientes(TamanoPagina: 1), ct);
            _todosSocios = [];
            if (socios.EsExitoso && socios.Valor.Total > 0)
            {
                var completo = await _mediador.Send(new ListarClientes(TamanoPagina: socios.Valor.Total), ct);
                if (completo.EsExitoso)
                {
                    _todosSocios = completo.Valor.Items;
                }
            }

            ConstruirTablero(_todosSocios, _filasMora);
            AplicarPeriodo();
        }, _navigationStore.MostrarErrorInesperado);
    }

    private (DateOnly Desde, DateOnly Hasta) RangoEfectivo()
    {
        if (Desde is not null || Hasta is not null)
        {
            return (
                Desde.HasValue ? DateOnly.FromDateTime(Desde.Value) : DateOnly.MinValue,
                Hasta.HasValue ? DateOnly.FromDateTime(Hasta.Value) : _hoy);
        }

        return PresetSeleccionado switch
        {
            "Últimos 30 días" => (_hoy.AddDays(-29), _hoy),
            "Últimos 90 días" => (_hoy.AddDays(-89), _hoy),
            "Año actual" => (new DateOnly(_hoy.Year, 1, 1), _hoy),
            _ => (DateOnly.MinValue, _hoy),
        };
    }

    private void AplicarPeriodo()
    {
        // La dona (composición actual) y las barras de mora (foto sin fecha en
        // el DTO) no dependen del período; aquí van los 8 KPIs del tablero.
        var (desde, hasta) = RangoEfectivo();
        var altas = _todosSocios
            .Where(s => s.FechaIngreso >= desde && s.FechaIngreso <= hasta)
            .ToList();
        var longitud = (hasta.ToDateTime(TimeOnly.MinValue) - desde.ToDateTime(TimeOnly.MinValue)).Days + 1;
        var previoHasta = desde.AddDays(-1);
        var previoDesde = previoHasta.AddDays(-(longitud - 1));
        var altasPrevias = _todosSocios.Count(s => s.FechaIngreso >= previoDesde && s.FechaIngreso <= previoHasta);

        var activos = _todosSocios.Count(s => s.EstaActivo);
        SociosActivos = activos.ToString("N0", CultureInfo.InvariantCulture);
        (SociosActivosTendencia, SociosActivosTendenciaKind) = altas.Count > 0
            ? ($"+{altas.Count.ToString("N0", CultureInfo.InvariantCulture)} en el período", "buena")
            : ("Sin altas", "neutra");

        AltasPeriodo = altas.Count.ToString("N0", CultureInfo.InvariantCulture);
        (AltasTendencia, AltasTendenciaKind) = altasPrevias == 0
            ? altas.Count > 0 ? ("Primeros ingresos", "buena") : ("Sin altas", "neutra")
            : Porcentaje(altas.Count - altasPrevias, altasPrevias);

        var pendientes = _todosSocios.Count(s => s.Estado == nameof(EstadoCliente.Pendiente));
        var nuevosPendientes = altas.Count(s => s.Estado == nameof(EstadoCliente.Pendiente));
        Pendientes = pendientes.ToString("N0", CultureInfo.InvariantCulture);
        (PendientesTendencia, PendientesTendenciaKind) = nuevosPendientes > 0
            ? ($"+{nuevosPendientes.ToString("N0", CultureInfo.InvariantCulture)} nuevos", "mala")
            : ("Al día", "buena");

        var totalRiesgo = _filasMora.Sum(f => f.TotalAdeudado);
        CarteraRiesgo = $"${totalRiesgo.ToString("N0", CultureInfo.InvariantCulture)}";
        CarteraRiesgoSub = _filasMora.Count == 0
            ? "Sin mora"
            : $"{_filasMora.Count.ToString("N0", CultureInfo.InvariantCulture)} créditos en mora";

        CreditosMora = _filasMora.Count.ToString("N0", CultureInfo.InvariantCulture);
        CreditosMoraSub = _filasMora.Count == 0
            ? "Al día"
            : $"${totalRiesgo.ToString("N0", CultureInfo.InvariantCulture)} en riesgo";

        DiasMoraProm = _filasMora.Count == 0
            ? "—"
            : $"{_filasMora.Average(f => f.DiasMora).ToString("N1", CultureInfo.InvariantCulture)} días";
        DiasMoraPromSub = _filasMora.Count == 0
            ? "Sin mora"
            : $"Máx. {_filasMora.Max(f => f.DiasMora).ToString("N0", CultureInfo.InvariantCulture)} días";

        var sociosMora = _filasMora.Select(f => f.ClienteId).Distinct().Count();
        SociosEnMora = _todosSocios.Count == 0
            ? "0 %"
            : $"{(100.0 * sociosMora / _todosSocios.Count).ToString("N1", CultureInfo.InvariantCulture)} %";
        SociosEnMoraSub = sociosMora == 0
            ? "Sin mora"
            : $"{sociosMora.ToString("N0", CultureInfo.InvariantCulture)} socios";
    }

    private static (string Texto, string Kind) Porcentaje(int diferencia, int previo)
    {
        var pct = 100.0 * diferencia / previo;
        var signo = pct >= 0 ? "+" : string.Empty;
        return ($"{signo}{pct.ToString("N0", CultureInfo.InvariantCulture)}% vs anterior",
            pct >= 0 ? "buena" : "mala");
    }

    private void ConstruirTablero(IReadOnlyList<ClienteDto> socios, IReadOnlyList<FilaCarteraDto> mora)
    {
        string[] coloresEstado = ["#2E8B57", "#1A73E8", "#D4A017", "#B42318", "#8FA5BC"];
        var gruposSocios = socios.GroupBy(s => s.Estado)
            .OrderByDescending(g => g.Count())
            .ToList();
        SegmentosSocios = gruposSocios.Select((g, i) => new DatoGrafico(
            g.Key,
            g.Count(),
            g.Count().ToString("N0", CultureInfo.InvariantCulture),
            coloresEstado[i % coloresEstado.Length])).ToArray();
        TotalSociosTablero = socios.Count.ToString("N0", CultureInfo.InvariantCulture);

        var tramos = mora.GroupBy(f => f.Rango).OrderBy(g => g.Key, StringComparer.Ordinal).ToList();
        string[] paletaMora = ["#D4A017", "#B42318", "#1A73E8", "#5DC1B9", "#8FA5BC"];
        BarrasMora = tramos.Select((g, i) =>
        {
            var suma = g.Sum(f => f.TotalAdeudado);
            return new DatoGrafico(
                g.Key,
                (double)suma,
                $"${suma.ToString("N0", CultureInfo.InvariantCulture)}",
                paletaMora[i % paletaMora.Length]);
        }).ToArray();
        MaxMora = BarrasMora.Length == 0 ? 1 : BarrasMora.Max(b => b.Valor);
        var totalMora = mora.Sum(f => f.TotalAdeudado);
        TotalMoraTablero = $"${totalMora.ToString("N0", CultureInfo.InvariantCulture)}";
    }
}
