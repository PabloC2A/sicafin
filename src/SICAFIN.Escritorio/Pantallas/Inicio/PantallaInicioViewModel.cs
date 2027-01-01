using System.Globalization;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using Material.Icons;
using SICAFIN.Contratos.Reportes;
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
    string TextoTendencia,
    string TipoTendencia,
    IconoSicafin Icono,
    IBrush Acento);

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
    IBrush Fondo,
    IBrush Borde,
    IBrush ColorIcono);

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
    public string Subtitulo => datos.Subtitulo;
    public string NotaPie => datos.NotaPie;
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
                "CRITICA" or "CRÍTICA" => "Crítica",
                "ALTA" => "Alta",
                "MEDIA" => "Media",
                "BAJA" => "Baja",
                _ => "Revisión",
            },
            tramo.Severidad switch
            {
                "CRITICA" or "CRÍTICA" or "ALTA" => "error",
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
    public IReadOnlyList<KpiInicioPresentacion> KpisDestacados
    {
        get
        {
            var todos = Bloques.SelectMany(static b => b.Kpis)
                .Where(static k => k.Clave != "TOTAL_AHORRO_RANKING")
                .GroupBy(static k => k.Clave, StringComparer.Ordinal)
                .Select(static g => g.First())
                .ToList();
            var elegidos = new List<KpiTableroDatos>(4);
            foreach (var clave in OrdenKpisDestacados)
            {
                if (todos.FirstOrDefault(k => k.Clave == clave) is { } kpi)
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
                foreach (var extra in todos)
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
            return elegidos.Select(MapearKpi).ToArray();
        }
    }

    public bool HayKpisDestacados => KpisDestacados.Count > 0;

    /// <summary>Primera serie LINEA para la fila analítica principal.</summary>
    public SerieTableroDatos? SeriePrincipalLinea => TodasLasSeries()
        .FirstOrDefault(static s => s.Tipo == "LINEA" && s.Clave == "EVOLUCION_FLUJO")
        ?? TodasLasSeries().FirstOrDefault(static s => s.Tipo == "LINEA" && s.Clave == "DESEMBOLSOS")
        ?? TodasLasSeries().FirstOrDefault(static s => s.Tipo == "LINEA");

    /// <summary>Primera serie DONA para la fila analítica principal.</summary>
    public SerieTableroDatos? SeriePrincipalDona => TodasLasSeries()
        .FirstOrDefault(static s => s.Tipo == "DONA" && s.Clave == "COMPOSICION_CARTERA")
        ?? TodasLasSeries().FirstOrDefault(static s => s.Tipo == "DONA" && s.Clave == "COMPOSICION_SOCIOS")
        ?? TodasLasSeries().FirstOrDefault(static s => s.Tipo == "DONA");

    public bool HaySeriePrincipalLinea => SeriePrincipalLinea is not null;
    public bool HaySeriePrincipalDona => SeriePrincipalDona is not null;
    public bool HayFilaPrincipalAnalitica => HaySeriePrincipalLinea || HaySeriePrincipalDona;

    /// <summary>Serie comparativa principal (Flujo de caja o Ingresos vs Gastos).</summary>
    public SerieTableroDatos? SerieFlujoComparativo => TodasLasSeries()
        .FirstOrDefault(static s => s.Tipo == "COMPARATIVA" && s.Clave == "FLUJO")
        ?? TodasLasSeries().FirstOrDefault(static s => s.Tipo == "COMPARATIVA");

    public bool HayPanelFlujo => SerieFlujoComparativo is not null;

    public string FlujoEntradasTexto => ObtenerTextoKpi("FLUJO_FINANCIERO", "ENTRADAS") ?? "$ 0.00";
    public string FlujoSalidasTexto => ObtenerTextoKpi("FLUJO_FINANCIERO", "SALIDAS") ?? "$ 0.00";
    public string FlujoNetoTexto => ObtenerTextoKpi("FLUJO_FINANCIERO", "FLUJO_NETO") ?? "$ 0.00";

    /// <summary>Ranking Top 5 socios con mayor ahorro.</summary>
    public IReadOnlyList<RankingAhorroInicioPresentacion> RankingTop5 =>
        BloquesPresentacion.FirstOrDefault(static b => b.Clave == "RANKING_AHORROS")?.Ranking ?? [];

    public bool HayRankingTop5 => RankingTop5.Count > 0;
    public bool HayFilaOperativa => HayRankingTop5 || HayPanelFlujo;

    /// <summary>Resto de series autorizadas no mostradas en las filas principales.</summary>
    public IReadOnlyList<SerieTableroDatos> SeriesSecundarias
    {
        get
        {
            var usadas = new HashSet<SerieTableroDatos>();
            if (SeriePrincipalLinea is { } l) { usadas.Add(l); }
            if (SeriePrincipalDona is { } d) { usadas.Add(d); }
            if (SerieFlujoComparativo is { } f) { usadas.Add(f); }
            var todas = TodasLasSeries().Where(s => !usadas.Contains(s)).ToArray();
            var conDatos = todas.Where(static s => s.Puntos.Any(static p => p.Valor != 0 || p.ValorSecundario != 0 || p.ValorTerciario != 0)).ToArray();
            return conDatos.Length > 0 ? conDatos : todas;
        }
    }

    public bool HaySeriesSecundarias => SeriesSecundarias.Count > 0;

    /// <summary>Tramos de mora globales cuando el rol tiene autorización.</summary>
    public IReadOnlyList<TramoMoraInicioPresentacion> TramosMoraGlobal =>
        BloquesPresentacion.FirstOrDefault(static b => b.Clave == "MORA_Y_VENCIMIENTOS")?.TramosMora ?? [];

    public string TotalMoraTexto => ObtenerTextoKpi("MORA_Y_VENCIMIENTOS", "DEUDA_MORA") ?? "$ 0.00";
    public bool HayMora => TramosMoraGlobal.Count > 0;

    /// <summary>Tarjetas semánticas de alertas de cumplimiento, gobierno y seguridad.</summary>
    public IReadOnlyList<AlertaTableroResumen> AlertasCumplimiento
    {
        get
        {
            var bloque = Bloques.FirstOrDefault(static b => b.Clave == "CUMPLIMIENTO_GOBIERNO_Y_SEGURIDAD");
            if (bloque is null)
            {
                return [];
            }

            return bloque.Kpis.Select(static k =>
            {
                var (fondo, borde, colorIcono, icono) = k.Acento switch
                {
                    "error" => (FondoError, BordeError, TextoError, MaterialIconKind.AlertOutline),
                    "advertencia" => (FondoAdvertencia, BordeAdvertencia, TextoAdvertencia, MaterialIconKind.FileClockOutline),
                    "exito" => (FondoExito, BordeExito, TextoExito, MaterialIconKind.CheckCircleOutline),
                    _ => (FondoInfo, BordeInfo, TextoInfo, MaterialIconKind.InformationOutline),
                };
                if (k.Clave == "INCIDENTES_ABIERTOS") { icono = MaterialIconKind.ShieldAlertOutline; }
                else if (k.Clave == "USUARIOS_ACTIVOS") { icono = MaterialIconKind.AccountGroupOutline; }
                else if (k.Clave == "HALLAZGOS_ABIERTOS") { icono = MaterialIconKind.ClipboardCheckOutline; }

                return new AlertaTableroResumen(k.Etiqueta, k.TextoValor, k.Subtexto, icono, fondo, borde, colorIcono);
            }).ToArray();
        }
    }

    public bool HayAlertasCumplimiento => AlertasCumplimiento.Count > 0;
    public bool HayFilaRiesgoYAlertas => HayMora || HayAlertasCumplimiento;

    /// <summary>Bloque de caja propia (solo cajeros/supervisores/operador integral).</summary>
    public IReadOnlyList<KpiInicioPresentacion> KpisMiCaja =>
        Bloques.FirstOrDefault(static b => b.Clave == "TURNO_Y_PROYECCION")?.Kpis.Select(MapearKpi).ToArray() ?? [];

    public bool HayMiCaja => KpisMiCaja.Count > 0 || PuedeIrAVentanilla;

    public IReadOnlyList<BloqueInicioPresentacion> BloquesPresentacion
    {
        get
        {
            var totalAhorro = Bloques
                .SelectMany(static b => b.Kpis)
                .FirstOrDefault(static k => k.Clave is "TOTAL_AHORRO_RANKING" or "AHORRO_ACTIVO")?.ValorNumerico ?? 0L;
            return Bloques
                .Select(bloque => new BloqueInicioPresentacion(
                    bloque,
                    PuedeIrAVentanilla && bloque.Clave == "TURNO_Y_PROYECCION",
                    totalAhorro))
                .ToArray();
        }
    }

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

    private static readonly IBrush AcentoError = new ImmutableSolidColorBrush(Color.Parse("#B42318"));
    private static readonly IBrush AcentoExito = new ImmutableSolidColorBrush(Color.Parse("#2A9D8F"));
    private static readonly IBrush AcentoAdvertencia = new ImmutableSolidColorBrush(Color.Parse("#D4A017"));
    private static readonly IBrush AcentoPrimario = new ImmutableSolidColorBrush(Color.Parse("#1B4965"));
    private static readonly IBrush FondoError = new ImmutableSolidColorBrush(Color.Parse("#FEF2F2"));
    private static readonly IBrush BordeError = new ImmutableSolidColorBrush(Color.Parse("#FECACA"));
    private static readonly IBrush TextoError = new ImmutableSolidColorBrush(Color.Parse("#B42318"));
    private static readonly IBrush FondoAdvertencia = new ImmutableSolidColorBrush(Color.Parse("#FFFBEB"));
    private static readonly IBrush BordeAdvertencia = new ImmutableSolidColorBrush(Color.Parse("#FDE68A"));
    private static readonly IBrush TextoAdvertencia = new ImmutableSolidColorBrush(Color.Parse("#92400E"));
    private static readonly IBrush FondoExito = new ImmutableSolidColorBrush(Color.Parse("#F0FDF4"));
    private static readonly IBrush BordeExito = new ImmutableSolidColorBrush(Color.Parse("#BBF7D0"));
    private static readonly IBrush TextoExito = new ImmutableSolidColorBrush(Color.Parse("#137333"));
    private static readonly IBrush FondoInfo = new ImmutableSolidColorBrush(Color.Parse("#E8F0FE"));
    private static readonly IBrush BordeInfo = new ImmutableSolidColorBrush(Color.Parse("#BFDBFE"));
    private static readonly IBrush TextoInfo = new ImmutableSolidColorBrush(Color.Parse("#174EA6"));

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
        var acento = k.Acento switch
        {
            "error" => AcentoError,
            "exito" => AcentoExito,
            "advertencia" => AcentoAdvertencia,
            _ => AcentoPrimario,
        };
        return new KpiInicioPresentacion(
            k.Clave,
            k.Etiqueta,
            k.TextoValor,
            string.IsNullOrWhiteSpace(k.Subtexto) ? "Resumen vigente" : k.Subtexto,
            k.TendenciaTexto,
            k.TendenciaTipo,
            icono,
            acento);
    }

    private void NotificarSecciones()
    {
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
        if (_sesion is null || EstaCargando)
        {
            return;
        }
        MensajeValidacion = ValidarFechas();
        if (MensajeValidacion is not null)
        {
            return;
        }
        var periodo = Periodos.First(p => p.Texto == PeriodoSeleccionado).Clave;
        await CargarAsync(periodo, [], cancellationToken);
    }

    [RelayCommand]
    private async Task ReintentarBloqueAsync(ErrorBloqueTablero? error, CancellationToken cancellationToken)
    {
        if (error is null || _sesion is null || EstaCargando)
        {
            return;
        }
        var periodo = Periodos.First(p => p.Texto == PeriodoSeleccionado).Clave;
        await CargarAsync(periodo, [error.Clave], cancellationToken);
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

    private async Task CargarAsync(string periodo, IEnumerable<string> bloques, CancellationToken cancellationToken)
    {
        CancelarCarga();
        var carga = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _carga = carga;
        var generacion = Volatile.Read(ref _generacion);
        EstaCargando = true;
        MensajeError = null;
        CargaIniciada = true;
        OnPropertyChanged(nameof(SinBloques));
        try
        {
            var solicitud = new ResumenTableroSolicitud { Preset = periodo };
            if (EsPersonalizado)
            {
                solicitud.FechaDesde = FechaDesde?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty;
                solicitud.FechaHasta = FechaHasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty;
            }
            solicitud.BloquesSolicitados.AddRange(bloques);
            var respuesta = await _consultar(solicitud, carga.Token);
            if (generacion != Volatile.Read(ref _generacion) || carga.IsCancellationRequested)
            {
                return;
            }
            if (!respuesta.Exito)
            {
                MensajeError = respuesta.Error?.Mensaje ?? "No se pudo actualizar el tablero. Intente nuevamente.";
                return;
            }
            if (bloques.Any())
            {
                var claves = bloques.ToHashSet(StringComparer.Ordinal);
                foreach (var anterior in Bloques.Where(b => claves.Contains(b.Clave)).ToArray())
                {
                    Bloques.Remove(anterior);
                }
                foreach (var anterior in ErroresBloques.Where(b => claves.Contains(b.Clave)).ToArray())
                {
                    ErroresBloques.Remove(anterior);
                }
                foreach (var bloque in respuesta.Bloques)
                {
                    Bloques.Add(bloque);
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
            }
            foreach (var error in respuesta.ErroresBloques)
            {
                var previo = ErroresBloques.FirstOrDefault(e => e.Clave == error.Clave);
                if (previo is not null)
                {
                    ErroresBloques.Remove(previo);
                }
                ErroresBloques.Add(error);
            }
            RolVisible = string.IsNullOrWhiteSpace(respuesta.RolPrincipal) ? RolVisible : respuesta.RolPrincipal;
            ResumenAlertas = respuesta.ResumenAlertas;
            HayAlertas = respuesta.HayAlertas;
            PeriodoAplicado = $"{respuesta.FechaDesde} – {respuesta.FechaHasta} · {respuesta.Agrupacion}";
            NotificarSecciones();
        }
        catch (OperationCanceledException) when (carga.IsCancellationRequested)
        {
            // La respuesta cancelada se descarta al cambiar de usuario o liberar la pantalla.
        }
        catch (RpcException)
        {
            if (generacion == Volatile.Read(ref _generacion))
            {
                MensajeError = "No se pudo conectar con el servicio del tablero. Intente nuevamente.";
            }
        }
        finally
        {
            if (generacion == Volatile.Read(ref _generacion))
            {
                EstaCargando = false;
                OnPropertyChanged(nameof(SinBloques));
            }
            if (ReferenceEquals(_carga, carga))
            {
                _carga = null;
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
        return FechaDesde.Value.Date > FechaHasta.Value.Date ? "La fecha Desde no puede ser posterior a Hasta." : null;
    }

    private string TextoSaludo() => Canal.Reloj.GetLocalNow().Hour switch
    {
        < 12 => "Buenos días",
        < 19 => "Buenas tardes",
        _ => "Buenas noches",
    };

    private void CancelarCarga()
    {
        Interlocked.Increment(ref _generacion);
        var anterior = Interlocked.Exchange(ref _carga, null);
        anterior?.Cancel();
    }

    protected override void AlCambiarUsuario()
    {
        CancelarCarga();
        EstaCargando = false;
        _sesion = null;
        Bloques.Clear();
        ErroresBloques.Clear();
        HayAlertas = false;
        ResumenAlertas = string.Empty;
        CargaIniciada = false;
        MensajeError = null;
        NotificarSecciones();
        base.AlCambiarUsuario();
    }

    protected override void AlLiberar() => CancelarCarga();
}
