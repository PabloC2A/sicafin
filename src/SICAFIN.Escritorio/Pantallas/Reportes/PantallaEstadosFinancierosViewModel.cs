using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Reportes;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

public sealed record FormularioEmitirEstadoFinanciero(PantallaEstadosFinancierosViewModel Pantalla);
public sealed record FormularioFirmarEstadoFinanciero(PantallaEstadosFinancierosViewModel Pantalla, FilaEstadoFinancieroTabla Estado);
public sealed record FormularioReemplazarEstadoFinanciero(PantallaEstadosFinancierosViewModel Pantalla, FilaEstadoFinancieroTabla Estado);

/// <summary>Resumen de un estado financiero emitido.</summary>
public sealed record FilaEstadoFinancieroTabla(
    string ReporteEmitidoId,
    string TipoEstado,
    string FechaCorte,
    int Version,
    string Estado,
    int CantidadLineas,
    string Periodo = "")
{
    public string TipoVisible => PantallaEstadosFinancierosViewModel.EtiquetaTipo(TipoEstado);
    public string EstadoVisible => PantallaEstadosFinancierosViewModel.EtiquetaEstado(Estado);
    public string ReferenciaVisible => $"Referencia {PantallaEstadosFinancierosViewModel.Referencia(ReporteEmitidoId)}";
    public string TipoEstadoSemantico => Estado.Trim().ToUpperInvariant() switch
    {
        "FIRMADO" or "ACEPTADO" => "exito",
        "REEMPLAZADO" or "RECHAZADO" => "inactivo",
        "EMITIDO" or "GENERADO" or "VALIDADO" or "ENVIADO" => "informativo",
        _ => "inactivo",
    };
}

public sealed record TipoEstadoFinanciero(string Codigo, string Etiqueta);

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


    public IReadOnlyList<TipoEstadoFinanciero> TiposEstado { get; } =
        [new("SITUACION_FINANCIERA", "Situación financiera"), new("RESULTADOS", "Resultados"),
         new("CAMBIOS_PATRIMONIO", "Cambios en el patrimonio"), new("FLUJO_EFECTIVO", "Flujo de efectivo"), new("NOTAS", "Notas")];

    public TipoEstadoFinanciero? TipoSeleccionado
    {
        get => TiposEstado.FirstOrDefault(x => x.Codigo == TipoEstado);
        set
        {
            if (value is not null)
            {
                TipoEstado = value.Codigo;
            }
        }
    }

    partial void OnTipoEstadoChanged(string value) => OnPropertyChanged(nameof(TipoSeleccionado));

    public static string EtiquetaTipo(string valor) => valor switch
    {
        "SITUACION_FINANCIERA" => "Situación financiera",
        "RESULTADOS" => "Resultados",
        "CAMBIOS_PATRIMONIO" => "Cambios en el patrimonio",
        "FLUJO_EFECTIVO" => "Flujo de efectivo",
        "NOTAS" => "Notas",
        _ => "Tipo no reconocido",
    };

    public static string EtiquetaEstado(string valor) => valor switch
    {
        "EMITIDO" => "Emitido",
        "GENERADO" => "Generado",
        "VALIDADO" => "Validado",
        "ENVIADO" => "Enviado",
        "ACEPTADO" => "Aceptado",
        "RECHAZADO" => "Rechazado",
        "FIRMADO" => "Firmado",
        "REEMPLAZADO" => "Reemplazado",
        _ => "Estado no reconocido",
    };

    public static string Referencia(string valor) =>
        FormatosOperativos.FormatearReferencia(valor, FormatosOperativos.EstiloReferencia.UuidMayusculasSinPrefijo);

    public PantallaEstadosFinancierosViewModel PaginadorEstados => this;
    public int TotalEstados => TotalRegistros;
    public long TotalFirmados { get; private set; }
    public long TotalReemplazos { get; private set; }

    private void ActualizarTotales()
    {
        OnPropertyChanged(nameof(TotalEstados));
        OnPropertyChanged(nameof(TotalFirmados));
        OnPropertyChanged(nameof(TotalReemplazos));
    }
    public ObservableCollection<OpcionUsuarioCatalogo> UsuariosDisponibles { get; } = [];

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

    public string ResumenPeriodoEmision => string.IsNullOrWhiteSpace(PeriodoEmisionId)
        ? "No hay un período contable en esta sesión. Abra el período correspondiente en Contabilidad y vuelva aquí."
        : "Se usará el período contable vinculado a esta sesión.";

    public string ResumenArchivoEmision => FormatearResumen(
        ArchivoEmisionId,
        "Sin archivo adjunto (opcional).",
        "Archivo adjunto");

    public string ResumenReporteFirmar => FormatearResumen(
        ReporteFirmarId,
        "Seleccione un estado financiero emitido desde la tabla.",
        "Estado emitido");

    public string ResumenRepresentanteDignatario => FormatearResumen(
        RepresentanteDignatarioId,
        "Sin dignatario representante vinculado.",
        "Dignatario representante");

    public string ResumenEmisionAnterior => FormatearResumen(
        EmisionAnteriorId,
        "Seleccione una emisión anterior desde la tabla.",
        "Emisión anterior");

    public string ResumenArchivoReemplazo => FormatearResumen(
        ArchivoReemplazoId,
        "Sin archivo de reemplazo adjunto (opcional).",
        "Archivo adjunto");

    private static string FormatearResumen(string valor, string vacio, string etiqueta) =>
        string.IsNullOrWhiteSpace(valor) ? vacio : $"{etiqueta} · referencia {Referencia(valor)}";

    partial void OnContadorUsuarioSeleccionadoChanged(OpcionUsuarioCatalogo? value)
    {
        if (value is not null)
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

        if (string.IsNullOrWhiteSpace(PeriodoEmisionId)
            && Canal.Operativo.UltimoPeriodoContableId is { Length: > 0 } periodoId)
        {
            PeriodoEmisionId = periodoId;
        }

        var version = VersionSesion;
        await IniciarConsultaEmisionesAsync(1, ct: ct);
        if (!EsSesionVigente(version) || !PuedeConsultarEmisiones)
        {
            return;
        }

        var (usuarios, aviso) = await ConsultasRapidasCanal.ListarUsuariosActivosAsync(Canal, Plazo(), ct);
        if (!EsSesionVigente(version) || !PuedeConsultarEmisiones)
        {
            return;
        }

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
        ReporteFirmarId = EmisionAnteriorId = value?.ReporteEmitidoId ?? string.Empty;
    }

    [RelayCommand]
    private void AbrirAccionFila(FilaEstadoFinancieroTabla? fila)
    {
        if (!PuedeEditar || fila is null)
        {
            return;
        }

        AbrirFormularioFirma(fila);
    }

    [RelayCommand]
    private void AbrirFormularioFirma(FilaEstadoFinancieroTabla? fila)
    {
        if (!PuedeEditar || Ocupado || !FilaVigente(fila))
        {
            return;
        }

        EstadoSeleccionado = fila;
        ReporteFirmarId = fila!.ReporteEmitidoId;
        if (Canal.Operativo.UltimoDignatarioId is { Length: > 0 } dignatarioId)
        {
            RepresentanteDignatarioId = dignatarioId;
        }

        AbrirModalFlotante(new FormularioFirmarEstadoFinanciero(this, fila), 640);
    }

    [RelayCommand]
    private void AbrirFormularioReemplazo(FilaEstadoFinancieroTabla? fila)
    {
        if (!PuedeEditar || Ocupado || !FilaVigente(fila))
        {
            return;
        }

        EstadoSeleccionado = fila;
        EmisionAnteriorId = fila!.ReporteEmitidoId;
        AbrirModalFlotante(new FormularioReemplazarEstadoFinanciero(this, fila), 640);
    }

    private bool FilaVigente(FilaEstadoFinancieroTabla? fila) => fila is not null
        && !CargandoEmisiones
        && Elementos.Any(estado => string.Equals(estado.ReporteEmitidoId, fila.ReporteEmitidoId, StringComparison.OrdinalIgnoreCase));

    private static string Normalizar(string? valor) =>
        Guid.TryParse(valor, out var id) ? id.ToString("D") : (valor ?? string.Empty).Trim();

    private string ContextoFirma() => string.Join("|",
        Normalizar(ReporteFirmarId), Normalizar(EstadoSeleccionado?.ReporteEmitidoId),
        Normalizar(Canal.Operativo.UltimoReporteEmitidoId),
        Normalizar(RepresentanteDignatarioId), Normalizar(ContadorUsuarioId));

    private string ContextoReemplazo() => string.Join("|",
        Normalizar(EmisionAnteriorId), Normalizar(EstadoSeleccionado?.ReporteEmitidoId),
        Normalizar(Canal.Operativo.UltimoReporteEmitidoId),
        Normalizar(ArchivoReemplazoId));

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
        if (Canal.Operativo.UltimoDignatarioId is { Length: > 0 } dignatarioId)
        {
            RepresentanteDignatarioId = dignatarioId;
        }
    }

    [RelayCommand]
    private void AbrirFormularioEmision()
    {
        if (PuedeEditar && !Ocupado)
        {
            PeriodoEmisionId = Guid.TryParse(Canal.Operativo.UltimoPeriodoContableId, out var periodoId)
                ? periodoId.ToString("D")
                : string.Empty;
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
                ResumenEmision = $"Emitido {EtiquetaTipo(r.EstadoFinanciero!.TipoEstado)} · versión {r.EstadoFinanciero.Version} · {EtiquetaEstado(r.EstadoFinanciero.Estado)}";
                CerrarFormularioFlotanteAlExito();
                PublicarAviso(TipoNotificacion.Exito, $"Estado financiero {EtiquetaTipo(r.EstadoFinanciero.TipoEstado)} emitido.");
                _ = IniciarConsultaEmisionesAsync(1, preservarSeleccion: true);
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
                _ = IniciarConsultaEmisionesAsync(1, preservarSeleccion: true);
            },
            ct);
    }

    [RelayCommand]
    private void FirmarEstadoFinanciero()
    {
        if (!PuedeEditar || !FilaVigente(EstadoSeleccionado)
            || !string.Equals(ReporteFirmarId, EstadoSeleccionado?.ReporteEmitidoId, StringComparison.OrdinalIgnoreCase))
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

        var contexto = ContextoFirma();
        CerrarFormularioFlotanteAlExito();
        PrepararConfirmacion(
            "Confirmar firma de estado financiero",
            "Se registrarán las firmas del representante y del contador sobre el reporte emitido.",
            $"Estado: {ResumenReporteFirmar}\nRepresentante: {ResumenRepresentanteDignatario}\nContador: {ContadorUsuarioSeleccionado?.Etiqueta ?? "Sin asignar"}",
            "Firmar estado",
            token => EnviarFirmaAsync(solicitud, token),
            () => UsuarioActualId is not null && PuedeEditar && FilaVigente(EstadoSeleccionado)
                && string.Equals(ReporteFirmarId, EstadoSeleccionado?.ReporteEmitidoId, StringComparison.OrdinalIgnoreCase)
                && contexto == ContextoFirma());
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
                ResumenFirmaReemplazo = $"Firmado {EtiquetaTipo(r.EstadoFinanciero!.TipoEstado)} · {EtiquetaEstado(r.EstadoFinanciero.Estado)}";
                CerrarFormularioFlotanteAlExito();
                PublicarAviso(TipoNotificacion.Exito, "Estado financiero firmado correctamente.");
                _ = IniciarConsultaEmisionesAsync(PaginaActual, preservarSeleccion: true);
            },
            ct);

    [RelayCommand]
    private void ReemplazarEstadoFinanciero()
    {
        if (!PuedeEditar || !FilaVigente(EstadoSeleccionado)
            || !string.Equals(EmisionAnteriorId, EstadoSeleccionado?.ReporteEmitidoId, StringComparison.OrdinalIgnoreCase))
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

        var contexto = ContextoReemplazo();
        CerrarFormularioFlotanteAlExito();
        PrepararConfirmacion(
            "Confirmar reemplazo de estado financiero",
            "Esta acción genera una nueva versión del estado financiero sustituyendo la emisión anterior.",
            $"Emisión anterior: {ResumenEmisionAnterior}\nArchivo: {ResumenArchivoReemplazo}",
            "Reemplazar emisión",
            token => EnviarReemplazoAsync(solicitud, token),
            () => UsuarioActualId is not null && PuedeEditar && FilaVigente(EstadoSeleccionado)
                && string.Equals(EmisionAnteriorId, EstadoSeleccionado?.ReporteEmitidoId, StringComparison.OrdinalIgnoreCase)
                && contexto == ContextoReemplazo());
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
                ResumenFirmaReemplazo = $"Nueva versión {r.EstadoFinanciero!.Version} de {EtiquetaTipo(r.EstadoFinanciero.TipoEstado)}.";
                CerrarFormularioFlotanteAlExito();
                PublicarAviso(TipoNotificacion.Exito, $"Estado financiero reemplazado (v{r.EstadoFinanciero.Version}).");
                _ = IniciarConsultaEmisionesAsync(1, preservarSeleccion: true);
            },
            ct);

    internal void RegistrarEstadoEnSesion(EstadoFinancieroEmitidoDatos ef)
    {
        Canal.Operativo.UltimoPeriodoContableId = ef.PeriodoContableId;
        Canal.Operativo.UltimoReporteEmitidoId = ef.ReporteEmitidoId;
        ReporteFirmarId = ef.ReporteEmitidoId;
        EmisionAnteriorId = ef.ReporteEmitidoId;

        if (_historialConsultado)
        {
            return;
        }

        _estados.RemoveAll(x => string.Equals(x.ReporteEmitidoId, ef.ReporteEmitidoId, StringComparison.OrdinalIgnoreCase));
        _estados.Insert(0, new FilaEstadoFinancieroTabla(
            ef.ReporteEmitidoId,
            ef.TipoEstado,
            ef.FechaCorte,
            ef.Version,
            ef.Estado,
            ef.CantidadLineas));
        EstablecerPaginaEmisiones(1, _estados.Count, _estados.Count(x => x.Estado == "FIRMADO"),
            _estados.Count(x => x.Version > 1), [.. _estados.Take(TamanoPaginaEmisiones)]);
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
        ReiniciarListadoEmisiones();
    }
}
