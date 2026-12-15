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
public sealed record FilaReporteTabular(int Numero, string Contenido);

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

    public PaginadorLista<FilaReporteTabular> PaginadorBasico { get; } = new(10);
    public PaginadorLista<FilaReporteTabular> PaginadorOtro { get; } = new(10);
    public PaginadorLista<FilaReporteTabular> PaginadorStreaming { get; } = new(10);
    public ObservableCollection<OpcionCuentaContableCatalogo> CuentasContablesDisponibles { get; } = [];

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
        : $"Ejercicio contable vinculado ({EjercicioOtroId.Trim()}).";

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
    [NotifyPropertyChangedFor(nameof(TituloVistaPreviaVacia), nameof(MensajeVistaPreviaVacia))]
    public partial EstadoVistaPrevia EstadoVistaPreviaStreaming { get; private set; } = EstadoVistaPrevia.SinConsultar;

    public string TituloVistaPreviaVacia => EstadoVistaPreviaStreaming == EstadoVistaPrevia.SinResultados
        ? "Sin resultados en la vista previa"
        : "Sin vista previa cargada";

    public string MensajeVistaPreviaVacia => EstadoVistaPreviaStreaming == EstadoVistaPrevia.SinResultados
        ? "El reporte no tiene filas con estos filtros. Ajuste los filtros y vuelva a consultar."
        : "Seleccione Vista previa para consultar el reporte.";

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
                    _filasBasico.AddRange(FormatearFilasReporte(t));
                    var firmas = r.LineasFirmaManual.Count > 0 ? $" · Firmas: {string.Join(" / ", r.LineasFirmaManual)}" : string.Empty;
                    ResumenBasico = $"{t.Titulo} · Corte {FechaVisible.Formatear(t.FechaCorte)} · Cuadra: {(r.Cuadra ? "Sí" : "No")}{(r.EsPreliminar ? " · Preliminar" : string.Empty)}{firmas}";
                }

                PaginadorBasico.RefrescarFuente(_filasBasico);
                archivoRecibido = r.Archivo;
                if (string.IsNullOrEmpty(formatoExportacion))
                {
                    PublicarAviso(TipoNotificacion.Informacion, $"Reporte consultado ({_filasBasico.Count} filas).");
                }
            },
            LimpiarBasico,
            () => _filasBasico.Count > 0,
            "No se pudo consultar el reporte contable básico.",
            ct);

        if (archivoRecibido is { Contenido.Length: > 0 })
        {
            await GuardarArchivoReporteAsync(archivoRecibido, ct);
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
        var ejTexto = string.IsNullOrWhiteSpace(EjercicioOtroId) ? Canal.Operativo.UltimoEjercicioId : EjercicioOtroId;
        if (!FormatosOperativos.TryParseFechaIsoOpcional(FechaDesdeOtro, out var fechaDesde)
            || !FormatosOperativos.TryParseFechaIsoOpcional(FechaCorteOtro, out var fechaCorte)
            || !FormatosOperativos.TryParseUuidOpcional(ejTexto, out var ejercicioId))
        {
            PublicarAviso(TipoNotificacion.Error, "Verifique fechas opcionales (DD/MM/AAAA) y identificador de ejercicio.");
            return;
        }

        ArchivoExportadoReporte? archivoRecibido = null;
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
                    _filasOtro.AddRange(FormatearFilasReporte(t));
                    ResumenOtro = $"{t.Titulo} · Corte {FechaVisible.Formatear(t.FechaCorte)}{(t.EsPreliminar ? " · Preliminar" : string.Empty)}";
                }

                PaginadorOtro.RefrescarFuente(_filasOtro);
                archivoRecibido = r.Archivo;
                if (string.IsNullOrEmpty(formatoExportacion))
                {
                    PublicarAviso(TipoNotificacion.Informacion, $"Reporte consultado ({_filasOtro.Count} filas).");
                }
            },
            LimpiarOtro,
            () => _filasOtro.Count > 0,
            "No se pudo consultar el reporte contable.",
            ct);

        if (archivoRecibido is { Contenido.Length: > 0 })
        {
            await GuardarArchivoReporteAsync(archivoRecibido, ct);
        }
    }

    [RelayCommand]
    private async Task ConsultarStreamingAsync(CancellationToken ct)
    {
        if (!TryConstruirConsultaComun(out var consulta))
        {
            return;
        }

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
                var indice = 1;
                foreach (var fila in r.Filas)
                {
                    var celdas = r.Columnas.Select(col =>
                    {
                        var val = fila.Celdas.FirstOrDefault(c => c.Columna == col.Nombre)?.Valor ?? string.Empty;
                        return $"{col.Etiqueta}: {val}";
                    });
                    _filasStreaming.Add(new FilaReporteTabular(indice++, string.Join(" · ", celdas)));
                }

                PaginadorStreaming.RefrescarFuente(_filasStreaming);
                ResumenStreaming = $"{r.Titulo} · Corte {FechaVisible.Formatear(r.FechaCorte)}{(r.EsPreliminar ? " · Preliminar" : string.Empty)}";
                EstadoVistaPreviaStreaming = _filasStreaming.Count > 0
                    ? EstadoVistaPrevia.ConResultados
                    : EstadoVistaPrevia.SinResultados;
                PublicarAviso(TipoNotificacion.Informacion, $"Vista previa cargada ({_filasStreaming.Count} filas).");
            },
            LimpiarStreaming,
            () => _filasStreaming.Count > 0,
            "No se pudo consultar la vista previa del reporte.",
            ct);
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
        Ocupado = true;
        try
        {
            var destino = await _seleccionarRuta($"reporte-{tipoNombre}.pdf");
            if (string.IsNullOrWhiteSpace(destino) || ct.IsCancellationRequested)
            {
                return;
            }

            var vista = new VistaPreviaReporteViewModel(Canal, consulta, _ => Task.FromResult<string?>(destino));
            await vista.ImprimirCommand.ExecuteAsync(ct);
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
        finally
        {
            Ocupado = false;
        }
    }

    private async Task ExportarStreamingAsync(FormatoSalidaProto formato, CancellationToken ct)
    {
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
        Ocupado = true;
        try
        {
            destino = await _seleccionarRuta($"reporte-{tipoNombre}.{ext}");
            if (string.IsNullOrWhiteSpace(destino) || ct.IsCancellationRequested)
            {
                return;
            }

            var vista = new VistaPreviaReporteViewModel(Canal, consulta, _ => Task.FromResult<string?>(destino));
            await vista.ExportarAsync(formato, destino, ct);
            _ultimaVistaStreaming = vista;
            TieneArchivoStreaming = true;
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
            Ocupado = false;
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

    private async Task GuardarArchivoReporteAsync(ArchivoExportadoReporte archivo, CancellationToken ct)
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
        Ocupado = true;
        try
        {
            var guardado = await _guardarArchivo(nombre, bytes, ct);
            if (guardado)
            {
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
            Ocupado = false;
        }
    }

    private static IEnumerable<FilaReporteTabular> FormatearFilasReporte(TablaReporteTabular tabla)
    {
        var indice = 1;
        foreach (var fila in tabla.Filas)
        {
            var texto = string.Join(" · ", tabla.Columnas.Select(col =>
            {
                var valor = fila.Celdas.FirstOrDefault(c => c.Columna == col.Nombre)?.Valor ?? string.Empty;
                return $"{col.Etiqueta}: {valor}";
            }));
            yield return new FilaReporteTabular(indice++, texto);
        }
    }

    private void LimpiarBasico()
    {
        _filasBasico.Clear();
        ResumenBasico = string.Empty;
        PaginadorBasico.RefrescarFuente(_filasBasico);
    }

    private void LimpiarOtro()
    {
        _filasOtro.Clear();
        ResumenOtro = string.Empty;
        PaginadorOtro.RefrescarFuente(_filasOtro);
    }

    private void LimpiarStreaming()
    {
        _filasStreaming.Clear();
        _ultimaVistaStreaming = null;
        TieneArchivoStreaming = false;
        ResumenStreaming = string.Empty;
        EstadoVistaPreviaStreaming = EstadoVistaPrevia.SinConsultar;
        PaginadorStreaming.RefrescarFuente(_filasStreaming);
    }

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        CancelarConsultaActiva(ConsultarBasicoCommand, ConsultarOtroCommand, ConsultarStreamingCommand);
    }

    protected override void AlLiberar()
    {
        CancelarConsultaActiva(ConsultarBasicoCommand, ConsultarOtroCommand, ConsultarStreamingCommand);
        _guardarArchivo = null;
        _seleccionarRuta = null;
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
    }
}
