using System.Collections.ObjectModel;
using System.Globalization;
using System.Security.Cryptography;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Reportes;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Fila tabular formateada para presentación paginada de reportes contables.</summary>
public sealed record CeldaVisualReporte(string Texto, double Ancho);

/// <summary>Fila con celdas en el orden del contrato.</summary>
public sealed record FilaReporteTabular(int Numero, IReadOnlyList<CeldaVisualReporte> Celdas);

/// <summary>Proyección común de columnas y valores textuales del servidor.</summary>
public static class TablaVisualReporte
{
    public static (IReadOnlyList<CeldaVisualReporte> Cabecera, List<FilaReporteTabular> Filas) Crear(
        IEnumerable<(string Nombre, string Etiqueta)> columnas,
        IEnumerable<IEnumerable<(string Columna, string Valor)>> filas)
    {
        var definiciones = columnas.ToArray();
        var cabecera = definiciones.Select(c => new CeldaVisualReporte(c.Etiqueta,
            Math.Clamp(32d + c.Etiqueta.Length * 8d, 160d, 320d))).ToArray();
        var resultado = new List<FilaReporteTabular>();
        foreach (var fila in filas)
        {
            var valores = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var celda in fila)
            {
                valores[celda.Columna] = celda.Valor;
            }

            resultado.Add(new FilaReporteTabular(resultado.Count + 1,
                definiciones.Select((c, i) => new CeldaVisualReporte(
                    valores.GetValueOrDefault(c.Nombre, string.Empty), cabecera[i].Ancho)).ToArray()));
        }
        return (cabecera, resultado);
    }
}

/// <summary>Consulta y exportación PDF/Excel de reportes contables básicos, otros reportes y flujo SHA-256.</summary>
public sealed partial class PantallaReportesContablesViewModel(CanalServicio canal)
    : PantallaEscrituraViewModel(canal), IPantalla
{
    private readonly List<FilaReporteTabular> _filasBasico = [];
    private readonly List<FilaReporteTabular> _filasOtro = [];
    private readonly List<FilaReporteTabular> _filasStreaming = [];
    private Func<string, byte[], CancellationToken, Task<bool>>? _guardarArchivo;
    private Func<string, Task<string?>>? _seleccionarRuta;
    private VistaPreviaReporteViewModel? _ultimaVistaStreaming;

    [ObservableProperty]
    public partial string ConfirmacionExportacion { get; private set; } = string.Empty;

    /// <inheritdoc />
    public string Titulo => "Reportes contables y exportación";

    /// <inheritdoc />
    public string Modulo => "Reportes";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } =
    [
        CatalogoPermisos.ConsultarReportesContablesBasicos,
        CatalogoPermisos.ConsultarOtrosReportesContables,
        CatalogoPermisos.EmitirEstadosFinancieros,
    ];


    public IReadOnlyList<string> TiposBasicos { get; } =
        ["BALANCE_GENERAL", "ESTADO_RESULTADOS", "BALANCE_COMPROBACION", "MAYOR_GENERAL"];

    public IReadOnlyList<string> TiposOtros { get; } =
        ["DIARIO_GENERAL", "SALDOS_AL_CORTE", "FLUJO_EFECTIVO", "PRESUPUESTO_CONTRA_REAL", "PLAN_DE_CUENTAS"];

    public IReadOnlyList<OpcionTipoReporteStreaming> TiposStreaming { get; } =
    [
        new(TipoReporteContableProto.BalanceGeneral, "Balance general"),
        new(TipoReporteContableProto.EstadoResultados, "Estado de resultados"),
        new(TipoReporteContableProto.BalanceComprobacion, "Balance de comprobación"),
        new(TipoReporteContableProto.MayorGeneral, "Mayor general"),
        new(TipoReporteContableProto.DiarioGeneral, "Diario general"),
        new(TipoReporteContableProto.FlujoEfectivo, "Flujo de efectivo"),
        new(TipoReporteContableProto.PlanDeCuentas, "Plan de cuentas"),
    ];

    [ObservableProperty, NotifyPropertyChangedFor(nameof(AnchoBasico))] public partial IReadOnlyList<CeldaVisualReporte> CabeceraBasico { get; private set; } = [];
    [ObservableProperty, NotifyPropertyChangedFor(nameof(AnchoOtro))] public partial IReadOnlyList<CeldaVisualReporte> CabeceraOtro { get; private set; } = [];
    [ObservableProperty, NotifyPropertyChangedFor(nameof(AnchoStreaming))] public partial IReadOnlyList<CeldaVisualReporte> CabeceraStreaming { get; private set; } = [];
    public double AnchoBasico => 96 + CabeceraBasico.Sum(c => c.Ancho);
    public double AnchoOtro => 96 + CabeceraOtro.Sum(c => c.Ancho);
    public double AnchoStreaming => 96 + CabeceraStreaming.Sum(c => c.Ancho);
    private readonly CancellationTokenSource[] _cancelaciones = [new(), new(), new()];
    private readonly long[] _versionFiltros = new long[3];
    private bool _liberada;
    private object? _propietarioOcupado;

    private object AdquirirOcupado()
    {
        var propietario = new object();
        _propietarioOcupado = propietario;
        Ocupado = true;
        return propietario;
    }

    private void LiberarOcupado(object propietario)
    {
        if (ReferenceEquals(_propietarioOcupado, propietario))
        {
            _propietarioOcupado = null;
            Ocupado = false;
        }
    }

    public PaginadorLista<FilaReporteTabular> PaginadorBasico { get; } = new(8);
    public PaginadorLista<FilaReporteTabular> PaginadorOtro { get; } = new(8);
    public PaginadorLista<FilaReporteTabular> PaginadorStreaming { get; } = new(8);
    public ObservableCollection<OpcionCuentaContableCatalogo> CuentasContablesDisponibles { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarEstadoBasico), nameof(TituloEstadoBasico), nameof(MensajeEstadoBasico))]
    public partial EstadoVistaPrevia EstadoBasico { get; private set; } = EstadoVistaPrevia.SinConsultar;
    public bool MostrarEstadoBasico => EstadoBasico is EstadoVistaPrevia.SinConsultar or EstadoVistaPrevia.SinResultados or EstadoVistaPrevia.Error;
    public string TituloEstadoBasico => TituloEstado(EstadoBasico);
    public string MensajeEstadoBasico => MensajeEstado(EstadoBasico);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarEstadoOtro), nameof(TituloEstadoOtro), nameof(MensajeEstadoOtro))]
    public partial EstadoVistaPrevia EstadoOtro { get; private set; } = EstadoVistaPrevia.SinConsultar;
    public bool MostrarEstadoOtro => EstadoOtro is EstadoVistaPrevia.SinConsultar or EstadoVistaPrevia.SinResultados or EstadoVistaPrevia.Error;
    public string TituloEstadoOtro => TituloEstado(EstadoOtro);
    public string MensajeEstadoOtro => MensajeEstado(EstadoOtro);

    [ObservableProperty] public partial int IndicePestana { get; set; }
    [ObservableProperty] public partial bool PuedeBasicos { get; private set; } = true;
    [ObservableProperty] public partial bool PuedeOtros { get; private set; } = true;
    [ObservableProperty] public partial bool PuedeStreaming { get; private set; } = true;
    [ObservableProperty] public partial OpcionCuentaContableCatalogo? CuentaBasicoSeleccionada { get; set; }
    [ObservableProperty] public partial OpcionCuentaContableCatalogo? CuentaStreamingSeleccionada { get; set; }

    // --- Pestaña 0: Reportes contables básicos ---
    [ObservableProperty] public partial string TipoBasico { get; set; } = "BALANCE_GENERAL";
    [ObservableProperty] public partial string FechaCorteBasico { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaDesdeBasico { get; set; } = string.Empty;
    [ObservableProperty] public partial string NivelDetalleBasicoTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string CuentaBasicoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenBasico { get; private set; } = string.Empty;

    // --- Pestaña 1: Otros reportes contables ---
    [ObservableProperty] public partial string TipoOtro { get; set; } = "DIARIO_GENERAL";
    [ObservableProperty] public partial string FechaDesdeOtro { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaCorteOtro { get; set; } = string.Empty;
    [ObservableProperty] public partial string GruposContablesTexto { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenEjercicioOtro))]
    public partial string EjercicioOtroId { get; set; } = string.Empty;

    [ObservableProperty] public partial string ResumenOtro { get; private set; } = string.Empty;

    // --- Tab 2: Streaming Comun (VistaPreviaReporteViewModel) ---
    [ObservableProperty] public partial OpcionTipoReporteStreaming? TipoStreaming { get; set; }
    [ObservableProperty] public partial string FechaCorteStreaming { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaDesdeStreaming { get; set; } = string.Empty;
    [ObservableProperty] public partial string NivelStreamingTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial bool TieneArchivoStreaming { get; private set; }
    [ObservableProperty] public partial string CuentaStreamingId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenStreaming { get; private set; } = string.Empty;

    public string ResumenEjercicioOtro => string.IsNullOrWhiteSpace(EjercicioOtroId)
        ? "Todos los ejercicios o corte actual (opcional)."
        : "Se usará el ejercicio contable vinculado a esta sesión.";

    partial void OnCuentaBasicoSeleccionadaChanged(OpcionCuentaContableCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.CuentaContableId) || string.IsNullOrWhiteSpace(CuentaBasicoId)))
        {
            CuentaBasicoId = value.CuentaContableId;
        }
    }

    partial void OnCuentaStreamingSeleccionadaChanged(OpcionCuentaContableCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.CuentaContableId) || string.IsNullOrWhiteSpace(CuentaStreamingId)))
        {
            CuentaStreamingId = value.CuentaContableId;
        }
    }

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        if (UsuarioActualId is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(EjercicioOtroId) && !string.IsNullOrWhiteSpace(Canal.Operativo.UltimoEjercicioId))
        {
            EjercicioOtroId = Canal.Operativo.UltimoEjercicioId;
        }

        var (cuentas, aviso) = await ConsultasRapidasCanal.ListarCuentasContablesAsync(Canal, Plazo(), ct);
        CuentasContablesDisponibles.Clear();
        CuentasContablesDisponibles.Add(new OpcionCuentaContableCatalogo(string.Empty, "Todas las cuentas contables"));
        foreach (var cuenta in cuentas)
        {
            CuentasContablesDisponibles.Add(cuenta);
        }

        CuentaBasicoSeleccionada = SeleccionarCuenta(CuentaBasicoId);
        CuentaStreamingSeleccionada = SeleccionarCuenta(CuentaStreamingId);

        if (!string.IsNullOrWhiteSpace(aviso))
        {
            PublicarAviso(TipoNotificacion.Advertencia, aviso);
        }
    }

    private OpcionCuentaContableCatalogo? SeleccionarCuenta(string cuentaId) =>
        string.IsNullOrWhiteSpace(cuentaId)
            ? CuentasContablesDisponibles.FirstOrDefault()
            : CuentasContablesDisponibles.FirstOrDefault(x => string.Equals(x.CuentaContableId, cuentaId, StringComparison.OrdinalIgnoreCase));

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TituloVistaPreviaVacia), nameof(MensajeVistaPreviaVacia), nameof(MostrarEstadoStreaming))]
    public partial EstadoVistaPrevia EstadoVistaPreviaStreaming { get; private set; } = EstadoVistaPrevia.SinConsultar;

    public string TituloVistaPreviaVacia => TituloEstado(EstadoVistaPreviaStreaming);
    public string MensajeVistaPreviaVacia => MensajeEstado(EstadoVistaPreviaStreaming);
    public bool MostrarEstadoStreaming => EstadoVistaPreviaStreaming is EstadoVistaPrevia.SinConsultar or EstadoVistaPrevia.SinResultados or EstadoVistaPrevia.Error;

    private static string TituloEstado(EstadoVistaPrevia estado) => estado switch
    {
        EstadoVistaPrevia.SinResultados => "Sin resultados en la vista previa",
        EstadoVistaPrevia.Error => "No se pudo consultar",
        _ => "Sin vista previa cargada"
    };

    private static string MensajeEstado(EstadoVistaPrevia estado) => estado switch
    {
        EstadoVistaPrevia.SinResultados => "No hay filas para estos filtros. Ajuste los filtros y vuelva a consultar.",
        EstadoVistaPrevia.Error => "Revise la conexión y los filtros e intente nuevamente.",
        _ => "Seleccione Consultar o Vista previa para cargar el reporte."
    };

    /// <inheritdoc />
    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        var puedeBasicos = sesion.TieneCapacidad(CatalogoPermisos.ConsultarReportesContablesBasicos);
        var puedeOtros = sesion.TieneCapacidad(CatalogoPermisos.ConsultarOtrosReportesContables);
        var puedeEmitirEstados = sesion.TieneCapacidad(CatalogoPermisos.EmitirEstadosFinancieros);
        var puedeStreaming = puedeBasicos
            || puedeOtros
            || puedeEmitirEstados
            || sesion.TieneCapacidad(CatalogoPermisos.MantenerPlanDeCuentasYMatrizContable);
        EstablecerAutorizacion(puedeBasicos, puedeOtros, puedeStreaming);
    }

    internal void EstablecerAutorizacion(bool puedeBasicos, bool puedeOtros, bool puedeStreaming)
    {
        PuedeBasicos = puedeBasicos;
        PuedeOtros = puedeOtros;
        PuedeStreaming = puedeStreaming;
        IndicePestana = puedeBasicos ? 0 : puedeOtros ? 1 : 2;
    }

    internal void DesconectarArchivos()
    {
        _guardarArchivo = null;
        _seleccionarRuta = null;
    }

    internal void ConectarGuardador(Func<string, byte[], CancellationToken, Task<bool>> guardador) =>
        _guardarArchivo = guardador;

    internal void ConectarSelectorRuta(Func<string, Task<string?>> selector) =>
        _seleccionarRuta = selector;

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        if (Canal.Operativo.UltimoEjercicioId is { Length: > 0 } ejercicioId)
        {
            EjercicioOtroId = ejercicioId;
        }
    }

    [RelayCommand]
    private Task ConsultarBasicoAsync(CancellationToken ct) => EjecutarReporteBasicoAsync(string.Empty, ct);

    [RelayCommand]
    private Task ExportarBasicoPdfAsync(CancellationToken ct) => EjecutarReporteBasicoAsync("PDF", ct);

    [RelayCommand]
    private Task ExportarBasicoExcelAsync(CancellationToken ct) => EjecutarReporteBasicoAsync("EXCEL", ct);

    private async Task EjecutarReporteBasicoAsync(string formatoExportacion, CancellationToken ct)
    {
        if (!string.IsNullOrEmpty(formatoExportacion))
        {
            ConfirmacionExportacion = string.Empty;
        }
        if (_liberada)
        {
            return;
        }

        var version = _versionFiltros[0];
        using var vinculada = CancellationTokenSource.CreateLinkedTokenSource(ct, _cancelaciones[0].Token);
        ct = vinculada.Token;
        if (!FormatosOperativos.TryParseFechaIso(FechaCorteBasico, out var fechaCorte)
            || !FormatosOperativos.TryParseFechaIsoOpcional(FechaDesdeBasico, out var fechaDesde)
            || !FormatosOperativos.TryParseUuidOpcional(CuentaBasicoId, out var cuentaId))
        {
            PublicarAviso(TipoNotificacion.Error, "Verifique fecha de corte (DD/MM/AAAA), fecha desde opcional y identificador de cuenta.");
            return;
        }

        int? nivel = null;
        if (!string.IsNullOrWhiteSpace(NivelDetalleBasicoTexto))
        {
            if (!FormatosOperativos.TryParseEntero(NivelDetalleBasicoTexto, 1, 9, out var n))
            {
                PublicarAviso(TipoNotificacion.Error, "El nivel de detalle debe estar entre 1 y 9.");
                return;
            }

            nivel = n;
        }

        ArchivoExportadoReporte? archivoRecibido = null;
        if (UsuarioActualId is null || Ocupado || !PuedeBasicos)
        {
            return;
        }

        LimpiarBasico();
        EstadoBasico = EstadoVistaPrevia.Consultando;
        await EjecutarConsultaAsync(
            () => UsuarioActualId is not null && !Ocupado && PuedeBasicos,
            async token =>
            {
                var solicitud = new ConsultarReporteContableBasicoSolicitud
                {
                    TipoReporte = string.IsNullOrWhiteSpace(TipoBasico) ? "BALANCE_GENERAL" : TipoBasico,
                    FechaCorte = fechaCorte,
                    FechaDesde = fechaDesde,
                    CuentaContableId = cuentaId,
                    FormatoExportacion = formatoExportacion,
                };
                if (nivel is { } nValor)
                {
                    solicitud.NivelDetalle = nValor;
                }

                using var llamada = Canal.Cliente<ServicioReportesEIndicadores.ServicioReportesEIndicadoresClient>()
                    .ConsultarReporteContableBasicoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                _filasBasico.Clear();
                if (r.Tabla is { } t)
                {
                    var tabla = FormatearFilasReporte(t);
                    CabeceraBasico = tabla.Cabecera;
                    _filasBasico.AddRange(tabla.Filas);
                    var firmas = r.LineasFirmaManual.Count > 0 ? $" · Firmas: {string.Join(" / ", r.LineasFirmaManual)}" : string.Empty;
                    ResumenBasico = $"{t.Titulo} · Corte {FechaVisible.Formatear(t.FechaCorte)} · Cuadra: {(r.Cuadra ? "Sí" : "No")}{(r.EsPreliminar ? " · Preliminar" : string.Empty)}{firmas}";
                }

                PaginadorBasico.RefrescarFuente(_filasBasico);
                EstadoBasico = _filasBasico.Count > 0 ? EstadoVistaPrevia.ConResultados : EstadoVistaPrevia.SinResultados;
                archivoRecibido = r.Archivo;

            },
            LimpiarBasico,
            () => _filasBasico.Count > 0,
            "No se pudo consultar el reporte contable básico.",
            ct);
        if (version == _versionFiltros[0] && EstadoBasico == EstadoVistaPrevia.Consultando)
        {
            EstadoBasico = ct.IsCancellationRequested ? EstadoVistaPrevia.SinConsultar : EstadoVistaPrevia.Error;
        }

        if (version == _versionFiltros[0] && !ct.IsCancellationRequested && archivoRecibido is { Contenido.Length: > 0 })
        {
            await GuardarArchivoReporteAsync(archivoRecibido, () => version == _versionFiltros[0],
                formatoExportacion == "PDF" ? "basico-pdf" : "basico-excel", ct);
        }
    }

    [RelayCommand]
    private Task ConsultarOtroAsync(CancellationToken ct) => EjecutarOtroReporteAsync(string.Empty, ct);

    [RelayCommand]
    private Task ExportarOtroPdfAsync(CancellationToken ct) => EjecutarOtroReporteAsync("PDF", ct);

    [RelayCommand]
    private Task ExportarOtroExcelAsync(CancellationToken ct) => EjecutarOtroReporteAsync("EXCEL", ct);

    private async Task EjecutarOtroReporteAsync(string formatoExportacion, CancellationToken ct)
    {
        if (!string.IsNullOrEmpty(formatoExportacion))
        {
            ConfirmacionExportacion = string.Empty;
        }
        if (_liberada)
        {
            return;
        }

        var version = _versionFiltros[1];
        using var vinculada = CancellationTokenSource.CreateLinkedTokenSource(ct, _cancelaciones[1].Token);
        ct = vinculada.Token;
        var ejTexto = string.IsNullOrWhiteSpace(EjercicioOtroId) ? Canal.Operativo.UltimoEjercicioId : EjercicioOtroId;
        if (!FormatosOperativos.TryParseFechaIsoOpcional(FechaDesdeOtro, out var fechaDesde)
            || !FormatosOperativos.TryParseFechaIsoOpcional(FechaCorteOtro, out var fechaCorte)
            || !FormatosOperativos.TryParseUuidOpcional(ejTexto, out var ejercicioId))
        {
            PublicarAviso(TipoNotificacion.Error, "Verifique fechas opcionales (DD/MM/AAAA) y identificador de ejercicio.");
            return;
        }

        ArchivoExportadoReporte? archivoRecibido = null;
        if (UsuarioActualId is null || Ocupado || !PuedeOtros)
        {
            return;
        }

        LimpiarOtro();
        EstadoOtro = EstadoVistaPrevia.Consultando;
        await EjecutarConsultaAsync(
            () => UsuarioActualId is not null && !Ocupado && PuedeOtros,
            async token =>
            {
                var solicitud = new ConsultarOtroReporteContableSolicitud
                {
                    TipoReporte = string.IsNullOrWhiteSpace(TipoOtro) ? "DIARIO_GENERAL" : TipoOtro,
                    FechaDesde = fechaDesde,
                    FechaCorte = fechaCorte,
                    EjercicioId = ejercicioId,
                    FormatoExportacion = formatoExportacion,
                };
                if (!string.IsNullOrWhiteSpace(GruposContablesTexto))
                {
                    solicitud.GruposContables.AddRange(GruposContablesTexto
                        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
                }

                using var llamada = Canal.Cliente<ServicioReportesEIndicadores.ServicioReportesEIndicadoresClient>()
                    .ConsultarOtroReporteContableAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                _filasOtro.Clear();
                if (r.Tabla is { } t)
                {
                    var tabla = FormatearFilasReporte(t);
                    CabeceraOtro = tabla.Cabecera;
                    _filasOtro.AddRange(tabla.Filas);
                    ResumenOtro = $"{t.Titulo} · Corte {FechaVisible.Formatear(t.FechaCorte)}{(t.EsPreliminar ? " · Preliminar" : string.Empty)}";
                }

                PaginadorOtro.RefrescarFuente(_filasOtro);
                EstadoOtro = _filasOtro.Count > 0 ? EstadoVistaPrevia.ConResultados : EstadoVistaPrevia.SinResultados;
                archivoRecibido = r.Archivo;

            },
            LimpiarOtro,
            () => _filasOtro.Count > 0,
            "No se pudo consultar el reporte contable.",
            ct);
        if (version == _versionFiltros[1] && EstadoOtro == EstadoVistaPrevia.Consultando)
        {
            EstadoOtro = ct.IsCancellationRequested ? EstadoVistaPrevia.SinConsultar : EstadoVistaPrevia.Error;
        }

        if (version == _versionFiltros[1] && !ct.IsCancellationRequested && archivoRecibido is { Contenido.Length: > 0 })
        {
            await GuardarArchivoReporteAsync(archivoRecibido, () => version == _versionFiltros[1],
                formatoExportacion == "PDF" ? "otro-pdf" : "otro-excel", ct);
        }
    }

    [RelayCommand]
    private async Task ConsultarStreamingAsync(CancellationToken ct)
    {
        if (_liberada || UsuarioActualId is null || Ocupado)
        {
            return;
        }

        var version = _versionFiltros[2];
        using var vinculada = CancellationTokenSource.CreateLinkedTokenSource(ct, _cancelaciones[2].Token);
        ct = vinculada.Token;
        if (!TryConstruirConsultaComun(out var consulta))
        {
            return;
        }

        if (UsuarioActualId is null || Ocupado || !PuedeStreaming)
        {
            return;
        }

        LimpiarStreaming();
        EstadoVistaPreviaStreaming = EstadoVistaPrevia.Consultando;
        await EjecutarConsultaAsync(
            () => UsuarioActualId is not null && !Ocupado && PuedeStreaming,
            async token =>
            {
                using var llamada = Canal.Cliente<ServicioReportes.ServicioReportesClient>()
                    .ConsultarReporteContableAsync(consulta, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Error is null,
            static r => r.Error,
            r =>
            {
                _filasStreaming.Clear();
                var tabla = TablaVisualReporte.Crear(
                    r.Columnas.Select(c => (c.Nombre, c.Etiqueta)),
                    r.Filas.Select(f => f.Celdas.Select(c => (c.Columna, c.Valor))));
                CabeceraStreaming = tabla.Cabecera;
                _filasStreaming.AddRange(tabla.Filas);

                PaginadorStreaming.RefrescarFuente(_filasStreaming);
                ResumenStreaming = $"{r.Titulo} · Corte {FechaVisible.Formatear(r.FechaCorte)}{(r.EsPreliminar ? " · Preliminar" : string.Empty)}";
                EstadoVistaPreviaStreaming = _filasStreaming.Count > 0
                    ? EstadoVistaPrevia.ConResultados
                    : EstadoVistaPrevia.SinResultados;

            },
            LimpiarStreaming,
            () => _filasStreaming.Count > 0,
            "No se pudo consultar la vista previa del reporte.",
            ct);
        if (version == _versionFiltros[2] && EstadoVistaPreviaStreaming == EstadoVistaPrevia.Consultando)
        {
            EstadoVistaPreviaStreaming = ct.IsCancellationRequested ? EstadoVistaPrevia.SinConsultar : EstadoVistaPrevia.Error;
        }
    }

    [RelayCommand]
    private Task ExportarStreamingPdfAsync(CancellationToken ct) => ExportarStreamingAsync(FormatoSalidaProto.Pdf, ct);

    [RelayCommand]
    private Task ExportarStreamingExcelAsync(CancellationToken ct) => ExportarStreamingAsync(FormatoSalidaProto.Excel, ct);

    [RelayCommand]
    private void AbrirStreaming()
    {
        if (!TieneArchivoStreaming || _ultimaVistaStreaming is null)
        {
            PublicarAviso(TipoNotificacion.Advertencia, "Primero exporte un reporte para poder abrirlo.");
            return;
        }

        _ultimaVistaStreaming.AbrirCommand.Execute(null);
        if (!string.IsNullOrWhiteSpace(_ultimaVistaStreaming.Mensaje))
        {
            PublicarAviso(TipoNotificacion.Error, _ultimaVistaStreaming.Mensaje);
        }
    }

    [RelayCommand]
    private async Task ImprimirStreamingAsync(CancellationToken ct)
    {
        if (_liberada || UsuarioActualId is null || Ocupado)
        {
            return;
        }

        var version = _versionFiltros[2];
        using var vinculada = CancellationTokenSource.CreateLinkedTokenSource(ct, _cancelaciones[2].Token);
        ct = vinculada.Token;
        if (!PuedeStreaming || !TryConstruirConsultaComun(out var consulta))
        {
            return;
        }

        if (_seleccionarRuta is null)
        {
            PublicarAviso(TipoNotificacion.Error, "El selector de destino de archivo no está disponible.");
            return;
        }

        var tipoNombre = consulta.Tipo.ToString().ToLowerInvariant();
        var propietarioOcupado = AdquirirOcupado();
        try
        {
            var destino = await _seleccionarRuta($"reporte-{tipoNombre}.pdf");
            if (string.IsNullOrWhiteSpace(destino) || ct.IsCancellationRequested)
            {
                return;
            }

            var vista = new VistaPreviaReporteViewModel(Canal, consulta, _ => Task.FromResult<string?>(destino));
            await vista.ImprimirConCancelacionAsync(ct);
            if (version != _versionFiltros[2] || ct.IsCancellationRequested)
            {
                return;
            }

            _ultimaVistaStreaming = vista;
            TieneArchivoStreaming = File.Exists(destino);
            if (!string.IsNullOrWhiteSpace(vista.Mensaje))
            {
                PublicarAviso(TipoNotificacion.Advertencia, vista.Mensaje);
            }
            else
            {
                PublicarAviso(TipoNotificacion.Exito, $"Reporte enviado a imprimir desde {Path.GetFileName(destino)}.");
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        finally
        {
            LiberarOcupado(propietarioOcupado);
        }
    }

    private async Task ExportarStreamingAsync(FormatoSalidaProto formato, CancellationToken ct)
    {
        ConfirmacionExportacion = string.Empty;
        if (_liberada || UsuarioActualId is null || Ocupado)
        {
            return;
        }

        var version = _versionFiltros[2];
        using var vinculada = CancellationTokenSource.CreateLinkedTokenSource(ct, _cancelaciones[2].Token);
        ct = vinculada.Token;
        if (!PuedeStreaming || !TryConstruirConsultaComun(out var consulta))
        {
            return;
        }

        if (_seleccionarRuta is null)
        {
            PublicarAviso(TipoNotificacion.Error, "El selector de destino de archivo no está disponible.");
            return;
        }

        var tipoNombre = consulta.Tipo.ToString().ToLowerInvariant();
        var ext = formato == FormatoSalidaProto.Pdf ? "pdf" : "xlsx";
        string? destino;
        var propietarioOcupado = AdquirirOcupado();
        try
        {
            destino = await _seleccionarRuta($"reporte-{tipoNombre}.{ext}");
            if (string.IsNullOrWhiteSpace(destino) || ct.IsCancellationRequested)
            {
                return;
            }

            var vista = new VistaPreviaReporteViewModel(Canal, consulta, _ => Task.FromResult<string?>(destino));
            await vista.ExportarAsync(formato, destino, ct);
            if (version != _versionFiltros[2] || ct.IsCancellationRequested)
            {
                return;
            }

            _ultimaVistaStreaming = vista;
            TieneArchivoStreaming = true;
            ConfirmacionExportacion = formato == FormatoSalidaProto.Pdf ? "stream-pdf" : "stream-excel";
            PublicarAviso(TipoNotificacion.Exito, $"Reporte exportado con verificación SHA-256 en {Path.GetFileName(destino)}.");
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (InvalidDataException ex)
        {
            PublicarAviso(TipoNotificacion.Error, ex.Message);
        }
        catch (Exception ex) when (ex is RpcException or IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
        {
            PublicarAviso(TipoNotificacion.Error, "No se pudo exportar el reporte en la ubicación seleccionada.");
        }
        finally
        {
            LiberarOcupado(propietarioOcupado);
        }
    }

    private bool TryConstruirConsultaComun(out ConsultaReporteContableSolicitud consulta)
    {
        consulta = new ConsultaReporteContableSolicitud();
        if (!FormatosOperativos.TryParseFechaIsoOpcional(FechaCorteStreaming, out var fechaCorte)
            || !FormatosOperativos.TryParseFechaIsoOpcional(FechaDesdeStreaming, out var fechaDesde)
            || !FormatosOperativos.TryParseUuidOpcional(CuentaStreamingId, out var cuentaId))
        {
            PublicarAviso(TipoNotificacion.Error, "Verifique fechas opcionales (DD/MM/AAAA) y identificador de cuenta.");
            return false;
        }

        var opcion = TipoStreaming ?? TiposStreaming[0];
        consulta.Tipo = opcion.Valor;
        consulta.FechaCorte = fechaCorte;
        consulta.FechaDesde = fechaDesde;
        consulta.CuentaContableId = cuentaId;

        if (!string.IsNullOrWhiteSpace(NivelStreamingTexto))
        {
            if (!FormatosOperativos.TryParseEntero(NivelStreamingTexto, 1, 9, out var n))
            {
                PublicarAviso(TipoNotificacion.Error, "El nivel del reporte debe estar entre 1 y 9.");
                return false;
            }

            consulta.Nivel = n;
        }

        return true;
    }

    private async Task GuardarArchivoReporteAsync(ArchivoExportadoReporte archivo, Func<bool> vigente, string claveConfirmacion, CancellationToken ct)
    {
        if (_guardarArchivo is null)
        {
            PublicarAviso(TipoNotificacion.Error, "El selector de destino de archivo no está disponible.");
            return;
        }

        var bytes = archivo.Contenido.ToByteArray();
        if (!string.IsNullOrWhiteSpace(archivo.HuellaSha256))
        {
            var huellaCalculada = Convert.ToHexStringLower(SHA256.HashData(bytes));
            if (!string.Equals(huellaCalculada, archivo.HuellaSha256.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                PublicarAviso(TipoNotificacion.Error, "La huella SHA-256 del archivo recibido no coincide; se canceló el guardado.");
                return;
            }
        }

        var nombre = string.IsNullOrWhiteSpace(archivo.NombreArchivo)
            ? $"reporte-contable-{Canal.Reloj.GetUtcNow():yyyyMMddHHmmss}.bin"
            : archivo.NombreArchivo;
        if (Ocupado || !vigente())
        {
            return;
        }

        var propietarioOcupado = AdquirirOcupado();
        try
        {
            var guardado = await _guardarArchivo(nombre, bytes, ct);
            if (guardado && vigente() && !ct.IsCancellationRequested)
            {
                ConfirmacionExportacion = claveConfirmacion;
                PublicarAviso(TipoNotificacion.Exito, $"Archivo exportado: {nombre} (SHA-256: {archivo.HuellaSha256}).");
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
        {
            PublicarAviso(TipoNotificacion.Error, "No se pudo guardar el archivo del reporte en la ubicación seleccionada.");
        }
        finally
        {
            LiberarOcupado(propietarioOcupado);
        }
    }

    private static (IReadOnlyList<CeldaVisualReporte> Cabecera, List<FilaReporteTabular> Filas)
        FormatearFilasReporte(TablaReporteTabular tabla) =>
        TablaVisualReporte.Crear(tabla.Columnas.Select(c => (c.Nombre, c.Etiqueta)),
            tabla.Filas.Select(f => f.Celdas.Select(c => (c.Columna, c.Valor))));

    private void LimpiarBasico()
    {
        _filasBasico.Clear();
        EstadoBasico = EstadoVistaPrevia.SinConsultar;
        CabeceraBasico = [];
        ResumenBasico = string.Empty;
        PaginadorBasico.RefrescarFuente(_filasBasico);
    }

    private void LimpiarOtro()
    {
        _filasOtro.Clear();
        EstadoOtro = EstadoVistaPrevia.SinConsultar;
        CabeceraOtro = [];
        ResumenOtro = string.Empty;
        PaginadorOtro.RefrescarFuente(_filasOtro);
    }

    private void LimpiarStreaming()
    {
        _filasStreaming.Clear();
        CabeceraStreaming = [];
        _ultimaVistaStreaming = null;
        TieneArchivoStreaming = false;
        ResumenStreaming = string.Empty;
        EstadoVistaPreviaStreaming = EstadoVistaPrevia.SinConsultar;
        PaginadorStreaming.RefrescarFuente(_filasStreaming);
    }

    private void InvalidarFiltros(int pestaña)
    {
        if (_liberada)
        {
            return;
        }

        _versionFiltros[pestaña]++;
        _cancelaciones[pestaña].Cancel();
        _cancelaciones[pestaña].Dispose();
        _cancelaciones[pestaña] = new CancellationTokenSource();
        switch (pestaña)
        {
            case 0:
                if (ConsultarBasicoCommand.IsRunning || ExportarBasicoPdfCommand.IsRunning || ExportarBasicoExcelCommand.IsRunning)
                {
                    CancelarConsultaActiva(ConsultarBasicoCommand, ExportarBasicoPdfCommand, ExportarBasicoExcelCommand);
                }

                LimpiarBasico();
                break;
            case 1:
                if (ConsultarOtroCommand.IsRunning || ExportarOtroPdfCommand.IsRunning || ExportarOtroExcelCommand.IsRunning)
                {
                    CancelarConsultaActiva(ConsultarOtroCommand, ExportarOtroPdfCommand, ExportarOtroExcelCommand);
                }

                LimpiarOtro();
                break;
            case 2:
                if (ConsultarStreamingCommand.IsRunning || ExportarStreamingPdfCommand.IsRunning || ExportarStreamingExcelCommand.IsRunning || ImprimirStreamingCommand.IsRunning)
                {
                    CancelarConsultaActiva(ConsultarStreamingCommand, ExportarStreamingPdfCommand, ExportarStreamingExcelCommand, ImprimirStreamingCommand);
                }

                LimpiarStreaming();
                break;
        }
    }

    private void InvalidarTodas()
    {
        for (var i = 0; i < _cancelaciones.Length; i++)
        {
            InvalidarFiltros(i);
        }
    }

    partial void OnTipoBasicoChanged(string value) => InvalidarFiltros(0);
    partial void OnFechaCorteBasicoChanged(string value) => InvalidarFiltros(0);
    partial void OnFechaDesdeBasicoChanged(string value) => InvalidarFiltros(0);
    partial void OnNivelDetalleBasicoTextoChanged(string value) => InvalidarFiltros(0);
    partial void OnCuentaBasicoIdChanged(string value) => InvalidarFiltros(0);
    partial void OnTipoOtroChanged(string value) => InvalidarFiltros(1);
    partial void OnFechaDesdeOtroChanged(string value) => InvalidarFiltros(1);
    partial void OnFechaCorteOtroChanged(string value) => InvalidarFiltros(1);
    partial void OnGruposContablesTextoChanged(string value) => InvalidarFiltros(1);
    partial void OnEjercicioOtroIdChanged(string value) => InvalidarFiltros(1);
    partial void OnTipoStreamingChanged(OpcionTipoReporteStreaming? value) => InvalidarFiltros(2);
    partial void OnFechaCorteStreamingChanged(string value) => InvalidarFiltros(2);
    partial void OnFechaDesdeStreamingChanged(string value) => InvalidarFiltros(2);
    partial void OnNivelStreamingTextoChanged(string value) => InvalidarFiltros(2);
    partial void OnCuentaStreamingIdChanged(string value) => InvalidarFiltros(2);

    protected override void AlCambiarUsuario()
    {
        InvalidarTodas();
        base.AlCambiarUsuario();
    }

    protected override void AlLiberar()
    {
        _liberada = true;
        CancelarConsultaActiva(ConsultarBasicoCommand, ConsultarOtroCommand, ConsultarStreamingCommand,
            ExportarBasicoPdfCommand, ExportarBasicoExcelCommand, ExportarOtroPdfCommand,
            ExportarOtroExcelCommand, ExportarStreamingPdfCommand, ExportarStreamingExcelCommand, ImprimirStreamingCommand);
        DesconectarArchivos();
        for (var i = 0; i < _cancelaciones.Length; i++)
        {
            _versionFiltros[i]++;
            _cancelaciones[i].Cancel();
            _cancelaciones[i].Dispose();
        }
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        FechaCorteBasico = FechaDesdeBasico = NivelDetalleBasicoTexto = CuentaBasicoId =
            FechaDesdeOtro = FechaCorteOtro = GruposContablesTexto = EjercicioOtroId =
            FechaCorteStreaming = FechaDesdeStreaming = NivelStreamingTexto = CuentaStreamingId = string.Empty;
        TipoBasico = "BALANCE_GENERAL";
        TipoOtro = "DIARIO_GENERAL";
        TipoStreaming = TiposStreaming[0];
        CuentaBasicoSeleccionada = CuentasContablesDisponibles.FirstOrDefault();
        CuentaStreamingSeleccionada = CuentasContablesDisponibles.FirstOrDefault();
        LimpiarBasico();
        LimpiarOtro();
        LimpiarStreaming();
    }

    public sealed record OpcionTipoReporteStreaming(TipoReporteContableProto Valor, string Etiqueta);

    public enum EstadoVistaPrevia
    {
        SinConsultar,
        SinResultados,
        ConResultados,
        Consultando,
        Error,
    }
}
