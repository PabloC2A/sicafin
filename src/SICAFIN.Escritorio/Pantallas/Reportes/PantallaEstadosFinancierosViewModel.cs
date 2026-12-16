using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Reportes;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

public sealed record FormularioEmitirEstadoFinanciero(PantallaEstadosFinancierosViewModel Pantalla);

/// <summary>Estado financiero emitido durante la sesión operativa.</summary>
public sealed record FilaEstadoFinancieroTabla(
    string ReporteEmitidoId,
    string TipoEstado,
    string FechaCorte,
    int Version,
    string Estado,
    int CantidadLineas);

/// <summary>Emisión individual o en juego, firma y reemplazo de estados financieros.</summary>
public sealed partial class PantallaEstadosFinancierosViewModel(CanalServicio canal)
    : PantallaConConfirmacionViewModel(canal), IPantalla
{
    private readonly List<FilaEstadoFinancieroTabla> _estados = [];

    /// <inheritdoc />
    public string Titulo => "Estados financieros y firmas";

    /// <inheritdoc />
    public string Modulo => "Reportes";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.EmitirEstadosFinancieros];


    public IReadOnlyList<string> TiposEstado { get; } =
        ["SITUACION_FINANCIERA", "RESULTADOS", "CAMBIOS_PATRIMONIO", "FLUJO_EFECTIVO", "NOTAS"];

    public PaginadorLista<FilaEstadoFinancieroTabla> PaginadorEstados { get; } = new(8);
    public ObservableCollection<OpcionUsuarioCatalogo> UsuariosDisponibles { get; } = [];

    [ObservableProperty] public partial int IndicePestana { get; set; }
    [ObservableProperty] public partial FilaEstadoFinancieroTabla? EstadoSeleccionado { get; set; }
    [ObservableProperty] public partial OpcionUsuarioCatalogo? ContadorUsuarioSeleccionado { get; set; }

    // --- Tab 0: Emisión ---
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenPeriodoEmision))]
    public partial string PeriodoEmisionId { get; set; } = string.Empty;

    [ObservableProperty] public partial string TipoEstado { get; set; } = "SITUACION_FINANCIERA";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenArchivoEmision))]
    public partial string ArchivoEmisionId { get; set; } = string.Empty;

    [ObservableProperty] public partial string ResumenEmision { get; private set; } = string.Empty;

    // --- Tab 1: Firmas y reemplazo ---
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenReporteFirmar))]
    public partial string ReporteFirmarId { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenRepresentanteDignatario))]
    public partial string RepresentanteDignatarioId { get; set; } = string.Empty;

    [ObservableProperty] public partial string ContadorUsuarioId { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenEmisionAnterior))]
    public partial string EmisionAnteriorId { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenArchivoReemplazo))]
    public partial string ArchivoReemplazoId { get; set; } = string.Empty;

    [ObservableProperty] public partial string ResumenFirmaReemplazo { get; private set; } = string.Empty;

    public string ResumenPeriodoEmision => FormatearResumen(
        PeriodoEmisionId,
        "Sin período contable vinculado. Usa Precargar desde sesión.",
        "Período contable");

    public string ResumenArchivoEmision => FormatearResumen(
        ArchivoEmisionId,
        "Sin archivo adjunto (opcional).",
        "Archivo adjunto");

    public string ResumenReporteFirmar => FormatearResumen(
        ReporteFirmarId,
        "Sin estado financiero seleccionado. Elige uno emitido o usa Precargar desde sesión.",
        "Estado emitido");

    public string ResumenRepresentanteDignatario => FormatearResumen(
        RepresentanteDignatarioId,
        "Sin dignatario representante vinculado.",
        "Dignatario representante");

    public string ResumenEmisionAnterior => FormatearResumen(
        EmisionAnteriorId,
        "Sin emisión anterior seleccionada. Elige una fila o usa Precargar desde sesión.",
        "Emisión anterior");

    public string ResumenArchivoReemplazo => FormatearResumen(
        ArchivoReemplazoId,
        "Sin archivo de reemplazo adjunto (opcional).",
        "Archivo adjunto");

    private static string FormatearResumen(string valor, string vacio, string etiqueta) =>
        string.IsNullOrWhiteSpace(valor) ? vacio : $"{etiqueta} ({valor.Trim()}).";

    partial void OnContadorUsuarioSeleccionadoChanged(OpcionUsuarioCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.UsuarioId) || string.IsNullOrWhiteSpace(ContadorUsuarioId)))
        {
            ContadorUsuarioId = value.UsuarioId;
        }
    }

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        if (UsuarioActualId is null)
        {
            return;
        }

        var (usuarios, aviso) = await ConsultasRapidasCanal.ListarUsuariosActivosAsync(Canal, Plazo(), ct);
        UsuariosDisponibles.Clear();
        UsuariosDisponibles.Add(new OpcionUsuarioCatalogo(string.Empty, "Sin usuario contador asignado"));
        foreach (var usuario in usuarios)
        {
            UsuariosDisponibles.Add(usuario);
        }

        ContadorUsuarioSeleccionado = string.IsNullOrWhiteSpace(ContadorUsuarioId)
            ? UsuariosDisponibles.FirstOrDefault()
            : UsuariosDisponibles.FirstOrDefault(x => string.Equals(x.UsuarioId, ContadorUsuarioId, StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(aviso))
        {
            PublicarAviso(TipoNotificacion.Advertencia, aviso);
        }
    }

    partial void OnEstadoSeleccionadoChanged(FilaEstadoFinancieroTabla? value)
    {
        if (value is null)
        {
            return;
        }

        ReporteFirmarId = value.ReporteEmitidoId;
        EmisionAnteriorId = value.ReporteEmitidoId;
    }

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        if (Canal.Operativo.UltimoPeriodoContableId is { Length: > 0 } periodoId)
        {
            PeriodoEmisionId = periodoId;
        }

        if (Canal.Operativo.UltimoReporteEmitidoId is { Length: > 0 } reporteId)
        {
            ReporteFirmarId = reporteId;
            EmisionAnteriorId = reporteId;
        }
    }

    [RelayCommand]
    private void AbrirFormularioEmision()
    {
        if (PuedeEditar && !Ocupado)
        {
            AbrirModalFlotante(new FormularioEmitirEstadoFinanciero(this), 720);
        }
    }

    [RelayCommand]
    private async Task EmitirEstadoFinancieroAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        var perTexto = string.IsNullOrWhiteSpace(PeriodoEmisionId) ? Canal.Operativo.UltimoPeriodoContableId : PeriodoEmisionId;
        if (!FormatosOperativos.TryParseUuid(perTexto, out var periodoId)
            || !FormatosOperativos.TryParseUuidOpcional(ArchivoEmisionId, out var archivoId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese un identificador válido del período contable (y archivo opcional válido).");
            return;
        }

        var solicitud = new EmitirEstadoFinancieroSolicitud
        {
            PeriodoContableId = periodoId.ToString("D"),
            TipoEstado = string.IsNullOrWhiteSpace(TipoEstado) ? "SITUACION_FINANCIERA" : TipoEstado,
            ArchivoId = archivoId,
        };

        await EjecutarEscrituraAsync(
            "D10.EmitirEstadoFinanciero",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioReportesEIndicadores.ServicioReportesEIndicadoresClient>()
                    .EmitirEstadoFinancieroAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.EstadoFinanciero is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo emitir el estado financiero." },
            r =>
            {
                RegistrarEstadoEnSesion(r.EstadoFinanciero!);
                ResumenEmision = $"Emitido {r.EstadoFinanciero!.TipoEstado} · ID {r.EstadoFinanciero.ReporteEmitidoId} · v{r.EstadoFinanciero.Version} ({r.EstadoFinanciero.Estado})";
                CerrarFormularioFlotanteAlExito();
                PublicarAviso(TipoNotificacion.Exito, $"Estado financiero {r.EstadoFinanciero.TipoEstado} emitido.");
            },
            ct);
    }

    [RelayCommand]
    private async Task EmitirJuegoEstadosAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        var perTexto = string.IsNullOrWhiteSpace(PeriodoEmisionId) ? Canal.Operativo.UltimoPeriodoContableId : PeriodoEmisionId;
        if (!FormatosOperativos.TryParseUuid(perTexto, out var periodoId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese un identificador válido del período contable.");
            return;
        }

        var solicitud = new EmitirJuegoEstadosFinancierosSolicitud { PeriodoContableId = periodoId.ToString("D") };
        await EjecutarEscrituraAsync(
            "D10.EmitirJuegoEstadosFinancieros",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioReportesEIndicadores.ServicioReportesEIndicadoresClient>()
                    .EmitirJuegoEstadosFinancierosAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito ? null : r.Error ?? new Error { Mensaje = "No se pudo emitir el juego completo de estados financieros." },
            r =>
            {
                foreach (var ef in r.Estados)
                {
                    RegistrarEstadoEnSesion(ef);
                }

                ResumenEmision = $"Juego completo emitido al {FechaVisible.Formatear(r.FechaCorte)} · Estados: {r.Estados.Count}";
                CerrarFormularioFlotanteAlExito();
                PublicarAviso(TipoNotificacion.Exito, $"Juego de {r.Estados.Count} estados financieros emitido.");
            },
            ct);
    }

    [RelayCommand]
    private void FirmarEstadoFinanciero()
    {
        if (!PuedeEditar)
        {
            return;
        }

        var repTexto = string.IsNullOrWhiteSpace(ReporteFirmarId) ? Canal.Operativo.UltimoReporteEmitidoId : ReporteFirmarId;
        if (!FormatosOperativos.TryParseUuid(repTexto, out var reporteId)
            || !FormatosOperativos.TryParseUuid(RepresentanteDignatarioId, out var repId)
            || !FormatosOperativos.TryParseUuidOpcional(ContadorUsuarioId, out var contadorId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese identificador del reporte emitido, dignatario representante y usuario contador opcional válido.");
            return;
        }

        var solicitud = new FirmarEstadoFinancieroSolicitud
        {
            ReporteEmitidoId = reporteId.ToString("D"),
            RepresentanteDignatarioId = repId.ToString("D"),
            ContadorUsuarioId = contadorId,
        };

        PrepararConfirmacion(
            "Confirmar firma de estado financiero",
            "Se registrarán las firmas del representante y del contador sobre el reporte emitido.",
            $"Reporte ID: {solicitud.ReporteEmitidoId}\nRepresentante ID: {solicitud.RepresentanteDignatarioId}",
            "Firmar estado",
            token => EnviarFirmaAsync(solicitud, token),
            () => UsuarioActualId is not null && PuedeEditar);
    }

    private Task EnviarFirmaAsync(FirmarEstadoFinancieroSolicitud solicitud, CancellationToken ct) =>
        EjecutarEscrituraAsync(
            "D10.FirmarEstadoFinanciero",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioReportesEIndicadores.ServicioReportesEIndicadoresClient>()
                    .FirmarEstadoFinancieroAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.EstadoFinanciero is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo firmar el estado financiero." },
            r =>
            {
                RegistrarEstadoEnSesion(r.EstadoFinanciero!);
                ResumenFirmaReemplazo = $"Firmado {r.EstadoFinanciero!.TipoEstado} ({r.EstadoFinanciero.Estado}) · ID {r.EstadoFinanciero.ReporteEmitidoId}";
                PublicarAviso(TipoNotificacion.Exito, "Estado financiero firmado correctamente.");
            },
            ct);

    [RelayCommand]
    private void ReemplazarEstadoFinanciero()
    {
        if (!PuedeEditar)
        {
            return;
        }

        var antTexto = string.IsNullOrWhiteSpace(EmisionAnteriorId) ? Canal.Operativo.UltimoReporteEmitidoId : EmisionAnteriorId;
        if (!FormatosOperativos.TryParseUuid(antTexto, out var emisionAnteriorId)
            || !FormatosOperativos.TryParseUuidOpcional(ArchivoReemplazoId, out var archivoId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese el identificador de la emisión anterior a reemplazar.");
            return;
        }

        var solicitud = new ReemplazarEstadoFinancieroSolicitud
        {
            EmisionAnteriorId = emisionAnteriorId.ToString("D"),
            ArchivoId = archivoId,
        };

        PrepararConfirmacion(
            "Confirmar reemplazo de estado financiero",
            "Esta acción genera una nueva versión del estado financiero sustituyendo la emisión anterior.",
            $"Emisión anterior ID: {solicitud.EmisionAnteriorId}",
            "Reemplazar emisión",
            token => EnviarReemplazoAsync(solicitud, token),
            () => UsuarioActualId is not null && PuedeEditar);
    }

    private Task EnviarReemplazoAsync(ReemplazarEstadoFinancieroSolicitud solicitud, CancellationToken ct) =>
        EjecutarEscrituraAsync(
            "D10.ReemplazarEstadoFinanciero",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioReportesEIndicadores.ServicioReportesEIndicadoresClient>()
                    .ReemplazarEstadoFinancieroAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.EstadoFinanciero is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo reemplazar el estado financiero." },
            r =>
            {
                RegistrarEstadoEnSesion(r.EstadoFinanciero!);
                ResumenFirmaReemplazo = $"Nueva versión v{r.EstadoFinanciero!.Version} ({r.EstadoFinanciero.ReporteEmitidoId}) reemplaza a {r.EstadoFinanciero.ReemplazaEmisionId}";
                PublicarAviso(TipoNotificacion.Exito, $"Estado financiero reemplazado (v{r.EstadoFinanciero.Version}).");
            },
            ct);

    private void RegistrarEstadoEnSesion(EstadoFinancieroEmitidoDatos ef)
    {
        Canal.Operativo.UltimoPeriodoContableId = ef.PeriodoContableId;
        Canal.Operativo.UltimoReporteEmitidoId = ef.ReporteEmitidoId;
        ReporteFirmarId = ef.ReporteEmitidoId;
        EmisionAnteriorId = ef.ReporteEmitidoId;

        _estados.RemoveAll(x => string.Equals(x.ReporteEmitidoId, ef.ReporteEmitidoId, StringComparison.OrdinalIgnoreCase));
        _estados.Insert(0, new FilaEstadoFinancieroTabla(
            ef.ReporteEmitidoId,
            ef.TipoEstado,
            ef.FechaCorte,
            ef.Version,
            ef.Estado,
            ef.CantidadLineas));
        PaginadorEstados.RefrescarFuente(_estados);
    }

    protected override void LimpiarFormulario()
    {
        CancelarConfirmacion();
        PeriodoEmisionId = ArchivoEmisionId = ResumenEmision = ReporteFirmarId = RepresentanteDignatarioId =
            ContadorUsuarioId = EmisionAnteriorId = ArchivoReemplazoId = ResumenFirmaReemplazo = string.Empty;
        TipoEstado = "SITUACION_FINANCIERA";
        EstadoSeleccionado = null;
        ContadorUsuarioSeleccionado = UsuariosDisponibles.FirstOrDefault();
        _estados.Clear();
        PaginadorEstados.RefrescarFuente(_estados);
    }
}
