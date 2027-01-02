using System.Globalization;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using Material.Icons;
using SICAFIN.Contratos.Reportes;
using SICAFIN.Escritorio.Controles.Graficos;
using SICAFIN.Escritorio.Controles.Primitivos;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Insignia informativa del resumen del tablero.</summary>
public sealed record InsigniaTablero(string Texto, string Tipo);

/// <summary>KPI preparado para renderizado uniforme con <see cref="Controles.Tarjetas.TarjetaKpi"/>.</summary>
public sealed record KpiInicioPresentacion(
    string Clave,
    string Etiqueta,
    string Valor,
    string Subtexto,
    IconoSicafin Icono,
    IBrush? Acento,
    string? TipoAcento = null)
{
    public bool EsAcentoError => string.Equals(TipoAcento, "error", StringComparison.Ordinal);
    public bool EsAcentoExito => string.Equals(TipoAcento, "exito", StringComparison.Ordinal);
    public bool EsAcentoAdvertencia => string.Equals(TipoAcento, "advertencia", StringComparison.Ordinal);
}

/// <summary>Fila del ranking de ahorros con saldo formateado y participación real.</summary>
public sealed record RankingAhorroInicioPresentacion(
    int Posicion,
    string Nombre,
    string Monto,
    double ParticipacionPorcentaje,
    string ParticipacionTexto);

/// <summary>Tarjeta resumida de alerta de cumplimiento/gobierno.</summary>
public sealed record AlertaTableroResumen(
    string Etiqueta,
    string Valor,
    string Subtexto,
    MaterialIconKind Icono,
    string TipoSemantica)
{
    public bool EsError => string.Equals(TipoSemantica, "error", StringComparison.Ordinal);
    public bool EsAdvertencia => string.Equals(TipoSemantica, "advertencia", StringComparison.Ordinal);
    public bool EsExito => string.Equals(TipoSemantica, "exito", StringComparison.Ordinal);
    public bool EsInfo => !EsError && !EsAdvertencia && !EsExito;
}

/// <summary>Fila de mora con dinero y severidad preparados para lectura en la interfaz.</summary>
public sealed record TramoMoraInicioPresentacion(
    string Rango,
    long Creditos,
    int PorcentajeBps,
    string Monto,
    string SeveridadTexto,
    string SeveridadTipo);

/// <summary>Bloque de tablero con metadatos de presentación, sin modificar datos del servidor.</summary>
public sealed class BloqueInicioPresentacion(BloqueTableroDatos datos, bool mostrarIrAVentanilla, long totalAhorroActivo)
{
    public string Clave => datos.Clave;
    public string Titulo => datos.Titulo;
    public Google.Protobuf.Collections.RepeatedField<KpiTableroDatos> Kpis => datos.Kpis;
    public Google.Protobuf.Collections.RepeatedField<SerieTableroDatos> Series => datos.Series;

    public IReadOnlyList<RankingAhorroInicioPresentacion> Ranking => datos.Ranking
        .Select(fila =>
        {
            var baseTotal = totalAhorroActivo > 0
                ? (double)totalAhorroActivo
                : datos.Ranking.Sum(static r => Math.Max(0d, r.MontoCentavos));
            var pct = baseTotal > 0 ? Math.Clamp(Math.Max(0d, fila.MontoCentavos) / baseTotal * 100.0, 0, 100) : 0;
            return new RankingAhorroInicioPresentacion(
                fila.Posicion,
                fila.Nombre,
                FormatosOperativos.FormatearDolares(fila.MontoCentavos),
                pct,
                pct.ToString("0.00", CultureInfo.InvariantCulture) + "%");
        })
        .ToArray();

    public IReadOnlyList<TramoMoraInicioPresentacion> TramosMora => datos.TramosMora
        .Select(static tramo => new TramoMoraInicioPresentacion(
            tramo.Rango,
            tramo.Creditos,
            tramo.PorcentajeBps,
            FormatosOperativos.FormatearDolares(tramo.MontoCentavos),
            tramo.Severidad switch
            {
                "CRITICA" => "Crítica",
                "ALTA" => "Alta",
                "MEDIA" => "Media",
                "BAJA" => "Baja",
                _ => "Revisión",
            },
            tramo.Severidad switch
            {
                "CRITICA" or "ALTA" => "error",
                "MEDIA" => "advertencia",
                "BAJA" => "activa",
                _ => "inactiva",
            }))
        .ToArray();

    public bool MostrarIrAVentanilla { get; } = mostrarIrAVentanilla;
}

/// <summary>Consulta y presenta únicamente los bloques agregados y autorizados por el servidor.</summary>
public sealed partial class PantallaInicioViewModel : PantallaEscrituraViewModel, IPantalla
{
    private readonly Func<ResumenTableroSolicitud, CancellationToken, Task<ResumenTableroRespuesta>> _consultar;
    private readonly Lock _bloqueoCarga = new();

    private static readonly string[] OrdenKpisDestacados =
    [
        "SALDO_CAJA_ACTUAL", "SOCIOS_ACTIVOS", "CAPITAL_PENDIENTE", "AHORRO_ACTIVO",
        "FLUJO_NETO", "OPERACIONES_DIA", "INGRESOS_DIA", "ENTRADAS", "DEUDA_MORA",
        "CREDITOS_MORA", "ASIENTOS_PENDIENTES", "ALERTAS_CUMPLIMIENTO_ABIERTAS",
    ];

    /// <summary>Inicializa el tablero con el canal protegido de la sesión.</summary>
    public PantallaInicioViewModel(CanalServicio canal) : base(canal)
    {
        _consultar = (solicitud, cancellationToken) => Canal
            .Cliente<ServicioTableroIndicadores.ServicioTableroIndicadoresClient>()
            .ObtenerResumenTableroPorRolAsync(
                solicitud,
                deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(25)),
                cancellationToken: cancellationToken)
            .ResponseAsync;
    }

    internal PantallaInicioViewModel(
        CanalServicio canal,
        Func<ResumenTableroSolicitud, CancellationToken, Task<ResumenTableroRespuesta>> consultar) : this(canal)
    {
        ArgumentNullException.ThrowIfNull(consultar);
        _consultar = consultar;
    }

    private static readonly (string Clave, string Texto)[] Periodos =
    [
        ("30D", "Últimos 30 días"),
        ("90D", "Últimos 90 días"),
        ("6M", "Últimos 6 meses"),
        ("12M", "Últimos 12 meses"),
        ("ANIO", "Año actual"),
        ("PERSONALIZADO", "Personalizado"),
    ];

    private CancellationTokenSource? _carga;
    private ContextoSesionCliente? _sesion;
    private int _generacion;
    private int _liberado;
    private string? _periodoAplicadoClave;
    private string? _fechaDesdeAplicada;
    private string? _fechaHastaAplicada;

    private KpiInicioPresentacion[] _kpisDestacados = [];
    private SerieTableroDatos? _seriePrincipalLinea;
    private SerieTableroDatos? _seriePrincipalDona;
    private SerieTableroDatos? _serieFlujoComparativo;
    private IReadOnlyList<RankingAhorroInicioPresentacion> _rankingTop5 = [];
    private SerieTableroDatos[] _seriesSecundarias = [];
    private IReadOnlyList<TramoMoraInicioPresentacion> _tramosMoraGlobal = [];
    private AlertaTableroResumen[] _alertasCumplimiento = [];
    private KpiInicioPresentacion[] _kpisMiCaja = [];
    private BloqueInicioPresentacion[] _bloquesPresentacion = [];

    public string Titulo => "Inicio";
    public string Modulo => "Inicio";
    public IReadOnlyList<string> Permisos => [];
    public bool EsAccesoPrincipalDeSeccion => true;
    public IReadOnlyList<string> OpcionesPeriodo { get; } = Array.AsReadOnly(Periodos.Select(p => p.Texto).ToArray());

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EsPersonalizado))]
    public partial string PeriodoSeleccionado { get; set; } = Periodos[0].Texto;
    [ObservableProperty] public partial DateTimeOffset? FechaDesde { get; set; }
    [ObservableProperty] public partial DateTimeOffset? FechaHasta { get; set; }
    [ObservableProperty] public partial string? MensajeValidacion { get; set; }
    [ObservableProperty] public partial string? MensajeError { get; set; }
    [ObservableProperty] public partial string PeriodoAplicado { get; set; } = "Seleccione un período para consultar el tablero.";
    [ObservableProperty] public partial bool EstaCargando { get; set; }
    [ObservableProperty] public partial bool CargaIniciada { get; private set; }

    public bool EsPersonalizado => PeriodoSeleccionado == "Personalizado";
    public System.Collections.ObjectModel.ObservableCollection<BloqueTableroDatos> Bloques { get; } = [];
    public System.Collections.ObjectModel.ObservableCollection<ErrorBloqueTablero> ErroresBloques { get; } = [];

    /// <summary>Hasta 4 KPIs ejecutivos uniformes con <see cref="Controles.Tarjetas.TarjetaKpi"/>.</summary>
    public IReadOnlyList<KpiInicioPresentacion> KpisDestacados => _kpisDestacados;
    public bool HayKpisDestacados => _kpisDestacados.Length > 0;

    /// <summary>Primera serie LINEA para la fila analítica principal.</summary>
    public SerieTableroDatos? SeriePrincipalLinea => _seriePrincipalLinea;

    /// <summary>Primera serie DONA para la fila analítica principal.</summary>
    public SerieTableroDatos? SeriePrincipalDona => _seriePrincipalDona;

    public bool HaySeriePrincipalLinea => _seriePrincipalLinea is not null;
    public bool HaySeriePrincipalDona => _seriePrincipalDona is not null;
    public bool HayFilaPrincipalAnalitica => HaySeriePrincipalLinea || HaySeriePrincipalDona;

    /// <summary>Serie comparativa principal (Flujo de caja o Ingresos vs Gastos).</summary>
    public SerieTableroDatos? SerieFlujoComparativo => _serieFlujoComparativo;
    public bool HayPanelFlujo => _serieFlujoComparativo is not null;

    private bool EsSerieIngresosGastos =>
        string.Equals(_serieFlujoComparativo?.Clave, "INGRESOS_GASTOS", StringComparison.Ordinal);

    public string FlujoEtiquetaPrimaria => EsSerieIngresosGastos ? "Ingresos" : "Entradas";
    public string FlujoEtiquetaSecundaria => EsSerieIngresosGastos ? "Gastos" : "Salidas";
    public string FlujoEtiquetaNeta => EsSerieIngresosGastos ? "Resultado" : "Flujo neto";

    public string FlujoEntradasTexto => EsSerieIngresosGastos && _serieFlujoComparativo is { } ig1
        ? FormatosOperativos.FormatearDolares(VisualGraficoNativo.SumarSaturado(ig1.Puntos.Select(static p => p.Valor)))
        : ObtenerTextoKpi("FLUJO_FINANCIERO", "ENTRADAS") ?? "$ 0.00";

    public string FlujoSalidasTexto => EsSerieIngresosGastos && _serieFlujoComparativo is { } ig2
        ? FormatosOperativos.FormatearDolares(VisualGraficoNativo.SumarSaturado(ig2.Puntos.Select(static p => p.ValorSecundario)))
        : ObtenerTextoKpi("FLUJO_FINANCIERO", "SALIDAS") ?? "$ 0.00";

    public string FlujoNetoTexto
    {
        get
        {
            if (EsSerieIngresosGastos && _serieFlujoComparativo is { } ig)
            {
                var ingresos = VisualGraficoNativo.SumarSaturado(ig.Puntos.Select(static p => p.Valor));
                var gastos = VisualGraficoNativo.SumarSaturado(ig.Puntos.Select(static p => p.ValorSecundario));
                var resultado = VisualGraficoNativo.SumarSaturado([ingresos, gastos == long.MinValue ? long.MaxValue : -gastos]);
                return FormatosOperativos.FormatearDolares(resultado);
            }

            return ObtenerTextoKpi("FLUJO_FINANCIERO", "FLUJO_NETO") ?? "$ 0.00";
        }
    }

    /// <summary>Ranking Top 5 socios con mayor ahorro.</summary>
    public IReadOnlyList<RankingAhorroInicioPresentacion> RankingTop5 => _rankingTop5;
    public bool HayRankingTop5 => _rankingTop5.Count > 0;
    public bool HayFilaOperativa => HayRankingTop5 || HayPanelFlujo;

    /// <summary>Resto de series autorizadas no mostradas en las filas principales.</summary>
    public IReadOnlyList<SerieTableroDatos> SeriesSecundarias => _seriesSecundarias;
    public bool HaySeriesSecundarias => _seriesSecundarias.Length > 0;

    /// <summary>Tramos de mora globales cuando el rol tiene autorización.</summary>
    public IReadOnlyList<TramoMoraInicioPresentacion> TramosMoraGlobal => _tramosMoraGlobal;
    public string TotalMoraTexto => ObtenerTextoKpi("MORA_Y_VENCIMIENTOS", "DEUDA_MORA") ?? "$ 0.00";
    public bool HayMora => _tramosMoraGlobal.Count > 0;

    /// <summary>Tarjetas semánticas de alertas de cumplimiento, gobierno y seguridad.</summary>
    public IReadOnlyList<AlertaTableroResumen> AlertasCumplimiento => _alertasCumplimiento;
    public bool HayAlertasCumplimiento => _alertasCumplimiento.Length > 0;
    public bool HayFilaRiesgoYAlertas => HayMora || HayAlertasCumplimiento;

    /// <summary>Bloque de caja propia (solo cajeros/supervisores/operador integral).</summary>
    public IReadOnlyList<KpiInicioPresentacion> KpisMiCaja => _kpisMiCaja;
    public bool HayMiCaja => _kpisMiCaja.Length > 0 || PuedeIrAVentanilla;

    public IReadOnlyList<BloqueInicioPresentacion> BloquesPresentacion => _bloquesPresentacion;

    public bool PuedeIrAVentanilla => Bloques.Any(bloque => bloque.Clave == "TURNO_Y_PROYECCION" && bloque.MostrarIrAVentanilla)
        && PuedeNavegarVentanilla?.Invoke() == true;

    internal Action? AccionIrAVentanilla { get; set; }
    internal Func<bool>? PuedeNavegarVentanilla { get; set; }
    public string Saludo => $"{TextoSaludo()}, {_sesion?.NombreUsuario ?? "usuario"}";
    public string ContextoHero => $"{RolVisible} · {Canal.Reloj.GetLocalNow().ToString("d MMMM yyyy", CultureInfo.GetCultureInfo("es-EC"))}";
    public string RolVisible { get; private set; } = "Sesión autenticada";
    public string ResumenAlertas { get; private set; } = string.Empty;
    public bool HayAlertas { get; private set; }
    public bool SinBloques => CargaIniciada && !EstaCargando && Bloques.Count == 0 && ErroresBloques.Count == 0;
    public IReadOnlyList<InsigniaTablero> Insignias => HayAlertas
        ? [new(string.IsNullOrWhiteSpace(ResumenAlertas) ? "Alertas activas" : ResumenAlertas, "advertencia")]
        : [];

    private IEnumerable<SerieTableroDatos> TodasLasSeries() => Bloques.SelectMany(static b => b.Series);

    private string? ObtenerTextoKpi(string bloqueClave, string kpiClave) =>
        Bloques.FirstOrDefault(b => b.Clave == bloqueClave)?
            .Kpis.FirstOrDefault(k => k.Clave == kpiClave)?.TextoValor;

    private static KpiInicioPresentacion MapearKpi(KpiTableroDatos k)
    {
        var icono = k.Clave switch
        {
            "SALDO_CAJA_ACTUAL" or "ENTRADAS" or "INGRESOS_DIA" or "FLUJO_NETO" or "SALIDAS" or "SALIDAS_DIA" => IconoSicafin.Institucion,
            "SOCIOS_ACTIVOS" or "ALTAS_PERIODO" or "USUARIOS_ACTIVOS" => IconoSicafin.Personas,
            "CAPITAL_PENDIENTE" or "CARTERA_VENCIDA" or "DEUDA_MORA" or "CREDITOS_MORA" => IconoSicafin.Creditos,
            "AHORRO_ACTIVO" => IconoSicafin.Ahorros,
            "ALERTAS_CUMPLIMIENTO_ABIERTAS" or "ALERTAS_LAVADO_ABIERTAS" or "INCIDENTES_ABIERTOS" => IconoSicafin.Advertencia,
            "ASIENTOS_PENDIENTES" or "PERIODOS_ABIERTOS" => IconoSicafin.Contabilidad,
            "ROS_PENDIENTES" or "DERECHOS_PENDIENTES" or "HALLAZGOS_ABIERTOS" => IconoSicafin.Documento,
            _ => IconoSicafin.Indicador,
        };
        var tipoAcento = k.Acento is "error" or "exito" or "advertencia" ? k.Acento : null;
        return new KpiInicioPresentacion(
            k.Clave,
            k.Etiqueta,
            k.TextoValor,
            string.IsNullOrWhiteSpace(k.Subtexto) ? "Resumen vigente" : k.Subtexto,
            icono,
            Acento: null,
            TipoAcento: tipoAcento);
    }

    private void RecalcularProyecciones()
    {
        var todosKpis = Bloques.SelectMany(static b => b.Kpis)
            .Where(static k => k.Clave != "TOTAL_AHORRO_RANKING")
            .GroupBy(static k => k.Clave, StringComparer.Ordinal)
            .Select(static g => g.First())
            .ToList();
        var elegidos = new List<KpiTableroDatos>(4);
        foreach (var clave in OrdenKpisDestacados)
        {
            if (todosKpis.FirstOrDefault(k => k.Clave == clave) is { } kpi)
            {
                elegidos.Add(kpi);
                if (elegidos.Count == 4)
                {
                    break;
                }
            }
        }
        if (elegidos.Count < 4)
        {
            foreach (var extra in todosKpis)
            {
                if (!elegidos.Contains(extra))
                {
                    elegidos.Add(extra);
                    if (elegidos.Count == 4)
                    {
                        break;
                    }
                }
            }
        }
        _kpisDestacados = elegidos.Select(MapearKpi).ToArray();

        var totalAhorro = Bloques
            .SelectMany(static b => b.Kpis)
            .FirstOrDefault(static k => k.Clave is "TOTAL_AHORRO_RANKING" or "AHORRO_ACTIVO")?.ValorNumerico ?? 0L;
        _bloquesPresentacion = Bloques
            .Select(bloque => new BloqueInicioPresentacion(
                bloque,
                PuedeIrAVentanilla && bloque.Clave == "TURNO_Y_PROYECCION",
                totalAhorro))
            .ToArray();

        var series = TodasLasSeries().ToArray();
        _seriePrincipalLinea = series.FirstOrDefault(static s => s.Tipo == "LINEA" && s.Clave == "EVOLUCION_FLUJO")
            ?? series.FirstOrDefault(static s => s.Tipo == "LINEA" && s.Clave == "DESEMBOLSOS")
            ?? series.FirstOrDefault(static s => s.Tipo == "LINEA");
        _seriePrincipalDona = series.FirstOrDefault(static s => s.Tipo == "DONA" && s.Clave == "COMPOSICION_CARTERA")
            ?? series.FirstOrDefault(static s => s.Tipo == "DONA" && s.Clave == "COMPOSICION_SOCIOS")
            ?? series.FirstOrDefault(static s => s.Tipo == "DONA");
        _serieFlujoComparativo = series.FirstOrDefault(static s => s.Tipo == "COMPARATIVA" && s.Clave == "FLUJO")
            ?? series.FirstOrDefault(static s => s.Tipo == "COMPARATIVA");

        var usadas = new HashSet<SerieTableroDatos>();
        if (_seriePrincipalLinea is { } l) { usadas.Add(l); }
        if (_seriePrincipalDona is { } d) { usadas.Add(d); }
        if (_serieFlujoComparativo is { } f) { usadas.Add(f); }
        var restantes = series.Where(s => !usadas.Contains(s)).ToArray();
        var conDatos = restantes.Where(static s => s.Puntos.Any(static p => p.Valor != 0 || p.ValorSecundario != 0 || p.ValorTerciario != 0)).ToArray();
        _seriesSecundarias = conDatos.Length > 0 ? conDatos : restantes;

        _rankingTop5 = _bloquesPresentacion.FirstOrDefault(static b => b.Clave == "RANKING_AHORROS")?.Ranking ?? [];
        _tramosMoraGlobal = _bloquesPresentacion.FirstOrDefault(static b => b.Clave == "MORA_Y_VENCIMIENTOS")?.TramosMora ?? [];

        var kpisAlertas = Bloques
            .Where(static b => b.Clave is "CUMPLIMIENTO_PLA" or "GOBIERNO_Y_DERECHOS" or "AUDITORIA_Y_SEGURIDAD" or "CUMPLIMIENTO_GOBIERNO_Y_SEGURIDAD")
            .SelectMany(static b => b.Kpis)
            .ToArray();
        _alertasCumplimiento = kpisAlertas.Select(static k =>
        {
            var (tipoSemantica, icono) = k.Acento switch
            {
                "error" => ("error", MaterialIconKind.AlertOutline),
                "advertencia" => ("advertencia", MaterialIconKind.FileClockOutline),
                "exito" => ("exito", MaterialIconKind.CheckCircleOutline),
                _ => ("info", MaterialIconKind.InformationOutline),
            };
            if (k.Clave == "INCIDENTES_ABIERTOS") { icono = MaterialIconKind.ShieldAlertOutline; }
            else if (k.Clave == "USUARIOS_ACTIVOS") { icono = MaterialIconKind.AccountGroupOutline; }
            else if (k.Clave == "HALLAZGOS_ABIERTOS") { icono = MaterialIconKind.ClipboardCheckOutline; }

            return new AlertaTableroResumen(k.Etiqueta, k.TextoValor, k.Subtexto, icono, tipoSemantica);
        }).ToArray();

        _kpisMiCaja = Bloques.FirstOrDefault(static b => b.Clave == "TURNO_Y_PROYECCION")?.Kpis.Select(MapearKpi).ToArray() ?? [];
    }

    private void NotificarSecciones()
    {
        RecalcularProyecciones();
        OnPropertyChanged(nameof(RolVisible));
        OnPropertyChanged(nameof(ContextoHero));
        OnPropertyChanged(nameof(Insignias));
        OnPropertyChanged(nameof(KpisDestacados));
        OnPropertyChanged(nameof(HayKpisDestacados));
        OnPropertyChanged(nameof(SeriePrincipalLinea));
        OnPropertyChanged(nameof(SeriePrincipalDona));
        OnPropertyChanged(nameof(HaySeriePrincipalLinea));
        OnPropertyChanged(nameof(HaySeriePrincipalDona));
        OnPropertyChanged(nameof(HayFilaPrincipalAnalitica));
        OnPropertyChanged(nameof(SerieFlujoComparativo));
        OnPropertyChanged(nameof(HayPanelFlujo));
        OnPropertyChanged(nameof(FlujoEtiquetaPrimaria));
        OnPropertyChanged(nameof(FlujoEtiquetaSecundaria));
        OnPropertyChanged(nameof(FlujoEtiquetaNeta));
        OnPropertyChanged(nameof(FlujoEntradasTexto));
        OnPropertyChanged(nameof(FlujoSalidasTexto));
        OnPropertyChanged(nameof(FlujoNetoTexto));
        OnPropertyChanged(nameof(RankingTop5));
        OnPropertyChanged(nameof(HayRankingTop5));
        OnPropertyChanged(nameof(HayFilaOperativa));
        OnPropertyChanged(nameof(SeriesSecundarias));
        OnPropertyChanged(nameof(HaySeriesSecundarias));
        OnPropertyChanged(nameof(TramosMoraGlobal));
        OnPropertyChanged(nameof(TotalMoraTexto));
        OnPropertyChanged(nameof(HayMora));
        OnPropertyChanged(nameof(AlertasCumplimiento));
        OnPropertyChanged(nameof(HayAlertasCumplimiento));
        OnPropertyChanged(nameof(HayFilaRiesgoYAlertas));
        OnPropertyChanged(nameof(KpisMiCaja));
        OnPropertyChanged(nameof(HayMiCaja));
        OnPropertyChanged(nameof(BloquesPresentacion));
        OnPropertyChanged(nameof(PuedeIrAVentanilla));
        OnPropertyChanged(nameof(SinBloques));
    }

    private string ObtenerClavePeriodoActual() =>
        Periodos.FirstOrDefault(p => p.Texto == PeriodoSeleccionado).Clave ?? Periodos[0].Clave;

    private static bool EsErrorDeSesion(string? codigo) =>
        string.Equals(codigo, "E-SEG-SESION", StringComparison.Ordinal)
        || string.Equals(codigo, "E-SEG-SESION-VENCIDA", StringComparison.Ordinal)
        || string.Equals(codigo, "E-SEG-USUARIO-INACTIVO", StringComparison.Ordinal)
        || string.Equals(codigo, "E-SEG-SESION-BLOQUEADA", StringComparison.Ordinal);

    [RelayCommand]
    private void IrAVentanilla()
    {
        if (PuedeIrAVentanilla)
        {
            AccionIrAVentanilla?.Invoke();
        }
    }

    [RelayCommand]
    private async Task ActualizarAsync(CancellationToken cancellationToken)
    {
        if (Volatile.Read(ref _liberado) != 0 || _sesion is null || EstaCargando)
        {
            return;
        }
        MensajeValidacion = ValidarFechas();
        if (MensajeValidacion is not null)
        {
            return;
        }
        await CargarAsync(ObtenerClavePeriodoActual(), [], cancellationToken);
    }

    partial void OnPeriodoSeleccionadoChanged(string value) => MensajeValidacion = null;

    [RelayCommand]
    private async Task ReintentarBloqueAsync(ErrorBloqueTablero? error, CancellationToken cancellationToken)
    {
        if (Volatile.Read(ref _liberado) != 0 || error is null || _sesion is null || EstaCargando)
        {
            return;
        }
        if (_periodoAplicadoClave is { } periodoAplicado)
        {
            await CargarAsync(periodoAplicado, [error.Clave], cancellationToken, _fechaDesdeAplicada, _fechaHastaAplicada);
            return;
        }
        MensajeValidacion = ValidarFechas();
        if (MensajeValidacion is not null)
        {
            return;
        }
        await CargarAsync(ObtenerClavePeriodoActual(), [error.Clave], cancellationToken);
    }

    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        _sesion = sesion;
        RolVisible = sesion.Roles.Count > 0 ? sesion.Roles[0] : "Sesión autenticada";
        OnPropertyChanged(nameof(Saludo));
        NotificarSecciones();
        _ = ActualizarCommand.ExecuteAsync(null);
    }

    private async Task CargarAsync(
        string periodo,
        IEnumerable<string> bloques,
        CancellationToken cancellationToken,
        string? fechaDesdeExplicita = null,
        string? fechaHastaExplicita = null)
    {
        if (Volatile.Read(ref _liberado) != 0)
        {
            return;
        }

        var bloquesLista = bloques as ICollection<string> ?? bloques.ToArray();
        var esParcial = bloquesLista.Count > 0;

        CancelarCarga();
        var carga = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        int generacion;
        lock (_bloqueoCarga)
        {
            if (Volatile.Read(ref _liberado) != 0)
            {
                carga.Dispose();
                return;
            }

            _carga = carga;
            generacion = Volatile.Read(ref _generacion);
        }
        EstaCargando = true;
        MensajeError = null;
        CargaIniciada = true;
        OnPropertyChanged(nameof(SinBloques));
        try
        {
            var solicitud = new ResumenTableroSolicitud { Preset = periodo };
            var esPeriodoPersonalizado = string.Equals(periodo, "PERSONALIZADO", StringComparison.Ordinal);
            var fechaDesde = esParcial
                ? fechaDesdeExplicita
                : (esPeriodoPersonalizado ? FechaDesde?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : null);
            var fechaHasta = esParcial
                ? fechaHastaExplicita
                : (esPeriodoPersonalizado ? FechaHasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : null);
            if (esPeriodoPersonalizado)
            {
                solicitud.FechaDesde = fechaDesde ?? string.Empty;
                solicitud.FechaHasta = fechaHasta ?? string.Empty;
            }
            solicitud.BloquesSolicitados.AddRange(bloquesLista);
            var respuesta = await _consultar(solicitud, carga.Token);
            if (generacion != Volatile.Read(ref _generacion) || carga.IsCancellationRequested)
            {
                return;
            }
            if (!respuesta.Exito)
            {
                var codigo = respuesta.Error?.Codigo;
                if (EsErrorDeSesion(codigo))
                {
                    Bloques.Clear();
                    ErroresBloques.Clear();
                    _periodoAplicadoClave = null;
                    _fechaDesdeAplicada = null;
                    _fechaHastaAplicada = null;
                    HayAlertas = false;
                    ResumenAlertas = string.Empty;
                    MensajeError = respuesta.Error?.Mensaje ?? "Su sesión dejó de ser válida.";
                    NotificarSecciones();
                    NotificarErrorSesion(codigo);
                    return;
                }
                MensajeError = respuesta.Error?.Mensaje ?? "No se pudo actualizar el tablero. Intente nuevamente.";
                return;
            }
            if (esParcial)
            {
                var claves = bloquesLista.ToHashSet(StringComparer.Ordinal);
                var indicesOriginales = new Dictionary<string, int>(StringComparer.Ordinal);
                for (var i = 0; i < Bloques.Count; i++)
                {
                    if (claves.Contains(Bloques[i].Clave))
                    {
                        indicesOriginales.TryAdd(Bloques[i].Clave, i);
                    }
                }
                foreach (var anterior in ErroresBloques.Where(e => claves.Contains(e.Clave)).ToArray())
                {
                    ErroresBloques.Remove(anterior);
                }
                var recibidas = new HashSet<string>(StringComparer.Ordinal);
                foreach (var bloque in respuesta.Bloques)
                {
                    recibidas.Add(bloque.Clave);
                    if (indicesOriginales.TryGetValue(bloque.Clave, out var indiceOriginal) && indiceOriginal < Bloques.Count)
                    {
                        Bloques[indiceOriginal] = bloque;
                    }
                    else
                    {
                        Bloques.Add(bloque);
                    }
                }
                foreach (var anterior in Bloques.Where(b => claves.Contains(b.Clave) && !recibidas.Contains(b.Clave)).ToArray())
                {
                    Bloques.Remove(anterior);
                }
            }
            else
            {
                Bloques.Clear();
                ErroresBloques.Clear();
                foreach (var bloque in respuesta.Bloques)
                {
                    Bloques.Add(bloque);
                }
                _periodoAplicadoClave = periodo;
                _fechaDesdeAplicada = fechaDesde;
                _fechaHastaAplicada = fechaHasta;
            }
            foreach (var error in respuesta.ErroresBloques)
            {
                var previo = ErroresBloques.FirstOrDefault(e => e.Clave == error.Clave);
                if (previo is not null)
                {
                    var indiceError = ErroresBloques.IndexOf(previo);
                    ErroresBloques[indiceError] = error;
                }
                else
                {
                    ErroresBloques.Add(error);
                }
            }
            RolVisible = string.IsNullOrWhiteSpace(respuesta.RolPrincipal) ? RolVisible : respuesta.RolPrincipal;
            if (esParcial)
            {
                HayAlertas = ErroresBloques.Count > 0;
                ResumenAlertas = ErroresBloques.Count switch
                {
                    0 => string.Empty,
                    1 => "1 bloque con error",
                    _ => $"{ErroresBloques.Count} bloques con error",
                };
            }
            else
            {
                ResumenAlertas = respuesta.ResumenAlertas;
                HayAlertas = respuesta.HayAlertas;
                PeriodoAplicado = $"{respuesta.FechaDesde} – {respuesta.FechaHasta} · {respuesta.Agrupacion}";
            }
            NotificarSecciones();
        }
        catch (OperationCanceledException) when (carga.IsCancellationRequested)
        {
            // La respuesta cancelada se descarta al cambiar de usuario o liberar la pantalla.
        }
        catch (ObjectDisposedException)
        {
            // El canal o la pantalla se liberaron mientras la consulta seguía en curso.
        }
        catch (InvalidOperationException) when (Canal.SesionBloqueada)
        {
            // La sesión está bloqueada localmente por inactividad; se omite el error de conexión.
        }
        catch (InvalidOperationException)
        {
            if (generacion == Volatile.Read(ref _generacion) && Volatile.Read(ref _liberado) == 0)
            {
                MensajeError = "No se pudo conectar con el servicio del tablero. Intente nuevamente.";
            }
        }
        catch (RpcException ex) when (!carga.IsCancellationRequested)
        {
            if (generacion == Volatile.Read(ref _generacion) && Volatile.Read(ref _liberado) == 0)
            {
                var codigo = ex.Trailers.GetValue("codigo-error");
                if (EsErrorDeSesion(codigo) || ex.StatusCode == StatusCode.Unauthenticated)
                {
                    Bloques.Clear();
                    ErroresBloques.Clear();
                    _periodoAplicadoClave = null;
                    _fechaDesdeAplicada = null;
                    _fechaHastaAplicada = null;
                    HayAlertas = false;
                    ResumenAlertas = string.Empty;
                    MensajeError = "Su sesión dejó de ser válida.";
                    NotificarSecciones();
                    NotificarErrorSesion(EsErrorDeSesion(codigo) ? codigo : "E-SEG-SESION");
                }
                else
                {
                    MensajeError = "No se pudo conectar con el servicio del tablero. Intente nuevamente.";
                }
            }
        }
        finally
        {
            if (generacion == Volatile.Read(ref _generacion))
            {
                EstaCargando = false;
                OnPropertyChanged(nameof(SinBloques));
            }
            lock (_bloqueoCarga)
            {
                if (ReferenceEquals(_carga, carga))
                {
                    _carga = null;
                }
            }
            carga.Dispose();
        }
    }

    private string? ValidarFechas()
    {
        if (!EsPersonalizado)
        {
            return null;
        }
        if (FechaDesde is null || FechaHasta is null)
        {
            return "Seleccione las fechas Desde y Hasta.";
        }
        var desde = DateOnly.FromDateTime(FechaDesde.Value.Date);
        var hasta = DateOnly.FromDateTime(FechaHasta.Value.Date);
        var hoy = DateOnly.FromDateTime(Canal.Reloj.GetLocalNow().Date);
        if (desde > hasta)
        {
            return "La fecha Desde no puede ser posterior a Hasta.";
        }
        if (hasta > hoy)
        {
            return "La fecha Hasta no puede ser futura.";
        }
        if (hasta.DayNumber - desde.DayNumber >= 366)
        {
            return "El rango personalizado no puede superar los 365 días.";
        }
        return null;
    }

    private string TextoSaludo() => Canal.Reloj.GetLocalNow().Hour switch
    {
        < 12 => "Buenos días",
        < 19 => "Buenas tardes",
        _ => "Buenas noches",
    };

    private void CancelarCarga()
    {
        CancellationTokenSource? anterior;
        lock (_bloqueoCarga)
        {
            Interlocked.Increment(ref _generacion);
            anterior = _carga;
            _carga = null;
        }

        if (anterior is null)
        {
            return;
        }

        try
        {
            anterior.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // La carga anterior ya finalizó y liberó su origen de cancelación.
        }
    }

    protected override void AlCambiarUsuario()
    {
        CancelarCarga();
        EstaCargando = false;
        _sesion = null;
        RolVisible = "Sesión autenticada";
        PeriodoSeleccionado = Periodos[0].Texto;
        FechaDesde = null;
        FechaHasta = null;
        MensajeValidacion = null;
        PeriodoAplicado = "Seleccione un período para consultar el tablero.";
        Bloques.Clear();
        ErroresBloques.Clear();
        _periodoAplicadoClave = null;
        _fechaDesdeAplicada = null;
        _fechaHastaAplicada = null;
        HayAlertas = false;
        ResumenAlertas = string.Empty;
        CargaIniciada = false;
        MensajeError = null;
        OnPropertyChanged(nameof(Saludo));
        NotificarSecciones();
        base.AlCambiarUsuario();
    }

    protected override void AlLiberar()
    {
        Interlocked.Exchange(ref _liberado, 1);
        CancelarCarga();
    }
}
