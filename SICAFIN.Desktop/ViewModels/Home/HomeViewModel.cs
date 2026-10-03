using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Material.Icons;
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
public sealed partial class HomeViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly NavigationStore _navigationStore;
    private readonly DateOnly _hoy;
    private IReadOnlyList<ClienteDto> _todosSocios = [];
    private IReadOnlyList<FilaCarteraDto> _filasMora = [];
    private IReadOnlyList<SICAFIN.Application.Caja.Dtos.MovimientoCajaDto> _movimientosCaja = [];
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
    private DatoGrafico[] _puntosFlujo = [];

    [ObservableProperty]
    private double _maxFlujo = 1;

    [ObservableProperty]
    private double _minFlujo;

    [ObservableProperty]
    private string _flujoIngresos = "$0";

    [ObservableProperty]
    private string _flujoEgresos = "$0";

    [ObservableProperty]
    private string _flujoNeto = "$0";

    [ObservableProperty]
    private bool _tieneFlujo;

    [ObservableProperty]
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
        : $"Turno abierto · {TurnoActivo.AbiertoPor}";

    public string TurnoBadgeKind => TurnoActivo is null ? "active" : "success";

    public string TurnoKpi => TurnoActivo is null ? "Cerrado" : "Abierto";

    public string TurnoKpiDetalle => TurnoActivo is null
        ? "Abra un turno para operar"
        : $"{TurnoActivo.AbiertoPor}";

    public string MoraTexto => CreditosEnMora == 0
        ? "Sin cuotas atrasadas"
        : $"{CreditosEnMora} con cuotas atrasadas";

    public string MoraBadgeKind => CreditosEnMora == 0 ? "success" : "error";

    public HomeViewModel(IMediator mediador, NavigationStore navigationStore, IFechaOperativa fecha)
    {
        BusyMessage = "Cargando inicio...";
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
    private void IrVentanilla() => _navigationStore.IrATurno();

    [RelayCommand]
    private void IrCobro() => _navigationStore.SolicitarNavegacion(Rutas.CobroCredito);

    [RelayCommand]
    private void IrSolicitud() => _navigationStore.SolicitarNavegacion(Rutas.SolicitudCredito);

    [RelayCommand]
    private void IrCartera() => _navigationStore.SolicitarNavegacion(Rutas.CarteraCredito);

    [RelayCommand]
    private void IrPadron() => _navigationStore.SolicitarNavegacion(Rutas.PadronClientes);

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
        ErrorConsulta = null;
        await EjecutarOperacionAsync(async () =>
        {
            var turnos = await _mediador.Send(new ObtenerTurnoDelOperador(), ct);
            if (turnos.EsExitoso) TurnoActivo = turnos.Valor;
            else ErrorConsulta = "No se pudo actualizar el turno de caja. Los datos mostrados pueden corresponder a la consulta anterior.";

            var mora = await _mediador.Send(new ListarCarteraVencida(), ct);
            if (mora.EsExitoso) _filasMora = mora.Valor;
            else ErrorConsulta = "No se pudo actualizar la mora. Los datos mostrados pueden corresponder a la consulta anterior.";
            CreditosEnMora = _filasMora.Count;

            var socios = await _mediador.Send(new ListarClientes(TamanoPagina: 1), ct);
            if (socios.EsExitoso)
            {
                if (socios.Valor.Total == 0) _todosSocios = [];
                else
                {
                    var completo = await _mediador.Send(new ListarClientes(TamanoPagina: socios.Valor.Total), ct);
                    if (completo.EsExitoso) _todosSocios = completo.Valor.Items;
                    else ErrorConsulta = "No se pudo actualizar el padrón de socios. Intente actualizar de nuevo.";
                }
            }
            else ErrorConsulta = "No se pudo actualizar el padrón de socios. Intente actualizar de nuevo.";

            ConstruirTablero(_todosSocios, _filasMora);
            var movimientos = await _mediador.Send(new ListarMovimientosCaja(_hoy.AddDays(-364), _hoy), ct);
            if (movimientos.EsExitoso) _movimientosCaja = movimientos.Valor;
            else ErrorConsulta = "No se pudo actualizar el flujo de caja. Intente actualizar de nuevo.";
            TieneFlujo = movimientos.EsExitoso;
            AplicarPeriodo();
        }, ex => { ErrorConsulta = "No se pudo actualizar todo el tablero. Intente de nuevo; los datos anteriores pueden seguir visibles."; _navigationStore.MostrarErrorInesperado(ex); });
    }

    private (DateOnly Desde, DateOnly Hasta) RangoEfectivo()
    {
        if (Desde is not null || Hasta is not null)
        {
            return (
                Desde.HasValue ? DateOnly.FromDateTime(Desde.Value) : InicioDatos(),
                Hasta.HasValue ? DateOnly.FromDateTime(Hasta.Value) : _hoy);
        }

        return PresetSeleccionado switch
        {
            "Últimos 30 días" => (_hoy.AddDays(-29), _hoy),
            "Últimos 90 días" => (_hoy.AddDays(-89), _hoy),
            "Año actual" => (new DateOnly(_hoy.Year, 1, 1), _hoy),
            _ => (InicioDatos(), _hoy),
        };
    }

    private DateOnly InicioDatos() => _todosSocios.Count == 0
        ? new DateOnly(_hoy.Year, 1, 1)
        : _todosSocios.Min(s => s.FechaIngreso);

    private void AplicarPeriodo()
    {
        // La dona (composición actual) y las barras de mora (foto sin fecha en
        // el DTO) no dependen del período; aquí van los 8 KPIs del tablero.
        var (desde, hasta) = RangoEfectivo();
        var altas = _todosSocios
            .Where(s => s.FechaIngreso >= desde && s.FechaIngreso <= hasta)
            .ToList();
        var longitud = (hasta.ToDateTime(TimeOnly.MinValue) - desde.ToDateTime(TimeOnly.MinValue)).Days + 1;
        var altasPrevias = 0;
        if (desde.DayNumber > 0)
        {
            var previoHasta = desde.AddDays(-1);
            var previoDesde = DateOnly.FromDayNumber(Math.Max(0, previoHasta.DayNumber - Math.Max(0, longitud - 1)));
            altasPrevias = _todosSocios.Count(s => s.FechaIngreso >= previoDesde && s.FechaIngreso <= previoHasta);
        }

        var activos = _todosSocios.Count(s => s.EstaActivo);
        SociosActivos = activos.ToString("N0", CultureInfo.InvariantCulture);
        (SociosActivosTendencia, SociosActivosTendenciaKind) = altas.Count > 0
            ? ($"+{altas.Count.ToString("N0", CultureInfo.InvariantCulture)} en el período", "buena")
            : ("Sin nuevos socios", "neutra");

        AltasPeriodo = altas.Count.ToString("N0", CultureInfo.InvariantCulture);
        (AltasTendencia, AltasTendenciaKind) = altasPrevias == 0
            ? altas.Count > 0 ? ("Primeros socios", "buena") : ("Sin nuevos socios", "neutra")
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
            ? "Sin atrasos"
            : $"{_filasMora.Count.ToString("N0", CultureInfo.InvariantCulture)} créditos atrasados";

        CreditosMora = _filasMora.Count.ToString("N0", CultureInfo.InvariantCulture);
        CreditosMoraSub = _filasMora.Count == 0
            ? "Al día"
            : $"${totalRiesgo.ToString("N0", CultureInfo.InvariantCulture)} en atraso";

        DiasMoraProm = _filasMora.Count == 0
            ? "—"
            : $"{_filasMora.Average(f => f.DiasMora).ToString("N1", CultureInfo.InvariantCulture)} días";
        DiasMoraPromSub = _filasMora.Count == 0
            ? "Sin atrasos"
            : $"Máx. {_filasMora.Max(f => f.DiasMora).ToString("N0", CultureInfo.InvariantCulture)} días";

        var sociosMora = _filasMora.Select(f => f.ClienteId).Distinct().Count();
        SociosEnMora = _todosSocios.Count == 0
            ? "0 %"
            : $"{(100.0 * sociosMora / _todosSocios.Count).ToString("N1", CultureInfo.InvariantCulture)} %";
        SociosEnMoraSub = sociosMora == 0
            ? "Sin atrasos"
            : $"{sociosMora.ToString("N0", CultureInfo.InvariantCulture)} socios";

        ConstruirLineaAltas(desde, hasta);
        ConstruirFlujo(desde, hasta);
        ConstruirAlertas();
    }

    private void ConstruirAlertas()
    {
        var alertas = new List<AlertaOperativa>();
        var pendientes = _todosSocios.Count(s => s.Estado == nameof(EstadoCliente.Pendiente));
        if (pendientes > 0)
        {
            alertas.Add(new AlertaOperativa(
                $"{pendientes.ToString("N0", CultureInfo.InvariantCulture)} solicitudes pendientes",
                "Socios por aprobar en la lista",
                MaterialIconKind.AccountClockOutline,
                "Ver lista",
                IrPadronCommand));
        }

        var tramoCritico = _filasMora
            .GroupBy(f => f.Rango)
            .OrderByDescending(g => g.Sum(f => f.TotalAdeudado))
            .FirstOrDefault();
        if (tramoCritico is not null)
        {
            var total = tramoCritico.Sum(f => f.TotalAdeudado);
            alertas.Add(new AlertaOperativa(
                $"${total.ToString("N0", CultureInfo.InvariantCulture)} en tramo {tramoCritico.Key}",
                $"{tramoCritico.Count().ToString("N0", CultureInfo.InvariantCulture)} créditos concentran el atraso",
                MaterialIconKind.AlertOutline,
                "Ver atrasos",
                IrCarteraCommand));
        }

        if (TurnoActivo is null)
        {
            alertas.Add(new AlertaOperativa(
                "Turno de caja cerrado",
                "Abra un turno para operar en ventanilla",
                MaterialIconKind.CashRegister,
                "Abrir turno",
                IrVentanillaCommand));
        }

        Alertas = alertas.ToArray();
        TodoAlDia = alertas.Count == 0;
    }

    private void ConstruirLineaAltas(DateOnly desde, DateOnly hasta)
    {
        var dias = (hasta.ToDateTime(TimeOnly.MinValue) - desde.ToDateTime(TimeOnly.MinValue)).Days;
        var cubetas = new List<(string Etiqueta, int Total)>();
        if (dias <= 92)
        {
            for (var inicio = desde; inicio <= hasta; inicio = inicio.AddDays(7))
            {
                var fin = inicio.AddDays(6) > hasta ? hasta : inicio.AddDays(6);
                var total = _todosSocios.Count(s => s.FechaIngreso >= inicio && s.FechaIngreso <= fin);
                cubetas.Add(($"{inicio.Day.ToString("00", CultureInfo.InvariantCulture)}/{inicio.Month.ToString("00", CultureInfo.InvariantCulture)}", total));
            }
        }
        else
        {
            var cursor = new DateOnly(desde.Year, desde.Month, 1);
            var ultimo = new DateOnly(hasta.Year, hasta.Month, 1);
            while (cursor <= ultimo)
            {
                var total = _todosSocios.Count(s => s.FechaIngreso.Year == cursor.Year && s.FechaIngreso.Month == cursor.Month);
                cubetas.Add(($"{cursor.Month.ToString("00", CultureInfo.InvariantCulture)}/{(cursor.Year % 100).ToString("00", CultureInfo.InvariantCulture)}", total));
                cursor = cursor.AddMonths(1);
            }
        }

        PuntosAltas = Diezmar(cubetas, cubeta => new DatoGrafico(
            cubeta.Etiqueta,
            cubeta.Total,
            cubeta.Total.ToString("N0", CultureInfo.InvariantCulture),
            "#1B4965"));
        MaxAltas = PuntosAltas.Length == 0 ? 1 : Math.Max(1, PuntosAltas.Max(p => p.Valor));
    }

    private void ConstruirFlujo(DateOnly desde, DateOnly hasta)
    {
        if (!TieneFlujo)
        {
            PuntosFlujo = [];
            return;
        }

        desde = desde < _hoy.AddDays(-364) ? _hoy.AddDays(-364) : desde;

        // Flujo de ventanilla (no del libro: cada asiento cuadra y su neto
        // diario siempre sería cero). Efecto positivo = ingresos, negativo = egresos.
        var movs = _movimientosCaja
            .Where(m => DateOnly.FromDateTime(m.Fecha) >= desde && DateOnly.FromDateTime(m.Fecha) <= hasta)
            .ToList();
        var cubetas = new List<(string Etiqueta, double Neto, decimal Ingresos, decimal Egresos)>();
        for (var dia = desde; dia <= hasta; dia = dia.AddDays(1))
        {
            var delDia = movs.Where(m => DateOnly.FromDateTime(m.Fecha) == dia).ToList();
            var ingresos = delDia.Where(m => m.Efecto > 0).Sum(m => m.Efecto);
            var egresos = delDia.Where(m => m.Efecto < 0).Sum(m => -m.Efecto);
            cubetas.Add(($"{dia.Day.ToString("00", CultureInfo.InvariantCulture)}/{dia.Month.ToString("00", CultureInfo.InvariantCulture)}", (double)(ingresos - egresos), ingresos, egresos));
        }

        var totalIngresos = cubetas.Sum(c => c.Ingresos);
        var totalEgresos = cubetas.Sum(c => c.Egresos);
        FlujoIngresos = $"${totalIngresos.ToString("N0", CultureInfo.InvariantCulture)}";
        FlujoEgresos = $"${totalEgresos.ToString("N0", CultureInfo.InvariantCulture)}";
        FlujoNeto = $"${(totalIngresos - totalEgresos).ToString("N0", CultureInfo.InvariantCulture)}";

        PuntosFlujo = Diezmar(cubetas, cubeta => new DatoGrafico(
            cubeta.Etiqueta,
            cubeta.Neto,
            $"${cubeta.Neto.ToString("N0", CultureInfo.InvariantCulture)}",
            cubeta.Neto >= 0 ? "#2E8B57" : "#B42318"));
        MaxFlujo = PuntosFlujo.Length == 0 ? 1 : PuntosFlujo.Max(p => p.Valor);
        MinFlujo = PuntosFlujo.Length == 0 ? 0 : PuntosFlujo.Min(p => p.Valor);
    }

    private static DatoGrafico[] Diezmar<T>(List<T> cubetas, Func<T, DatoGrafico> proyector)
    {
        // Etiqueta solo cada k cubetas para que el eje no se sature.
        var paso = Math.Max(1, cubetas.Count / 12);
        var resultado = new DatoGrafico[cubetas.Count];
        for (var i = 0; i < cubetas.Count; i++)
        {
            var dato = proyector(cubetas[i]);
            resultado[i] = i % paso == 0 || i == cubetas.Count - 1 ? dato : dato with { Etiqueta = string.Empty };
        }

        return resultado;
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
