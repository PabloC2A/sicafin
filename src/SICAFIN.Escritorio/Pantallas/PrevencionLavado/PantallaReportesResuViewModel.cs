using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.PrevencionLavado;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Formulario modal para generar un reporte RESU local por período contable.</summary>
public sealed record FormularioGenerarResu(PantallaReportesResuViewModel Pantalla);

/// <summary>Formulario modal para registrar la constancia manual de envío de un reporte RESU.</summary>
public sealed record FormularioConstanciaEnvioResu(PantallaReportesResuViewModel Pantalla);

/// <summary>Generación local de RESU / NO RESU y constancia manual de envío.</summary>
public sealed partial class PantallaReportesResuViewModel : PantallaOperativaViewModel, IPantalla
{
    /// <inheritdoc />
    private string _nombreArchivo = "resu.txt";
    private string _contenidoArchivo = string.Empty;
    private string? _emisionGenerada;
    private string[]? _emisionesConsulta;

    public PantallaReportesResuViewModel(CanalServicio canal) : base(canal)
    {
        TablaResu.FilaSeleccionada += fila =>
        {
            if (fila.Id is { Length: > 0 } id)
            {
                ReporteEmitidoId = id;
                Canal.Operativo.UltimoReporteEmitidoId = id;
            }
        };
    }

    /// <inheritdoc />
    public string Titulo => "Reportes RESU";

    /// <inheritdoc />
    public string Modulo => "Cumplimiento";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.GenerarResuYRegistrarSuEnvioManual];


    private ServicioPrevencionDeLavado.ServicioPrevencionDeLavadoClient Cliente =>
        Canal.Cliente<ServicioPrevencionDeLavado.ServicioPrevencionDeLavadoClient>();

    public IReadOnlyList<OpcionPrevencion> EstadosFiltro { get; } = [new("", "Todos"), new("GENERADO", "Generado"), new("ENVIADO", "Enviado"), new("RECHAZADO", "Rechazado")];

    public TablaTextoViewModel TablaResu { get; } = new("EMISIÓN", "CORTE", "VERSIÓN", "REGISTROS", "ESTADO");
    public TablaTextoViewModel TablaLineas { get; } = new("LÍNEA", "TRANSACCIÓN", "SOCIO", "VALOR", "UMBRAL");

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EstadoFiltroSeleccionado))]
    public partial string FiltroEstado { get; set; } = string.Empty;

    public OpcionPrevencion? EstadoFiltroSeleccionado
    {
        get => EstadosFiltro.FirstOrDefault(opcion => opcion.Codigo == FiltroEstado);
        set
        {
            if (value is not null)
            {
                FiltroEstado = value.Codigo;
            }
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenPeriodoContable))]
    public partial string PeriodoContableId { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenReemplazaEmision))]
    public partial string ReemplazaEmisionId { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenReporteEmitido))]
    public partial string ReporteEmitidoId { get; set; } = string.Empty;

    [ObservableProperty] public partial string FechaEnvio { get; set; } = string.Empty;
    [ObservableProperty] public partial string AcuseRecibo { get; set; } = string.Empty;
    [ObservableProperty] public partial bool Rechazado { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenAcuseArchivo))]
    public partial string AcuseArchivoId { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TieneArchivoLocal))]
    public partial string ResumenResu { get; private set; } = string.Empty;

    /// <summary>Indica si existe un archivo RESU / NO RESU generado disponible para guardar.</summary>
    public bool TieneArchivoLocal => _contenidoArchivo.Length > 0;

    public string ResumenPeriodoContable => FormatearResumenOpcional(
        PeriodoContableId,
        "Sin período contable vinculado.",
        "Período contable vinculado");

    public string ResumenReemplazaEmision => FormatearResumenOpcional(
        ReemplazaEmisionId,
        "Sin emisión anterior reemplazada.",
        "Emisión a reemplazar");

    public string ResumenReporteEmitido => FormatearResumenOpcional(
        ReporteEmitidoId,
        "Sin emisión seleccionada.",
        "Emisión RESU seleccionada");

    public string ResumenAcuseArchivo => FormatearResumenOpcional(
        AcuseArchivoId,
        "Sin archivo de acuse adjunto.",
        "Archivo de acuse");

    [ObservableProperty] public partial string ResumenIndicadores { get; private set; } = "Sin emisiones consultadas.";

    private static string FormatearResumenOpcional(string valor, string vacio, string etiqueta) =>
        string.IsNullOrWhiteSpace(valor) ? vacio : $"{etiqueta}.";

    protected override Task CargarInicialAlAbrirAsync(CancellationToken ct) =>
        UsuarioActualId is not null && !ct.IsCancellationRequested && ConsultarResuCommand.CanExecute(null)
            ? ConsultarResuCommand.ExecuteAsync(null)
            : Task.CompletedTask;

    [RelayCommand]
    private void AbrirGenerarResu()
    {
        if (PuedeEscribir)
        {
            AbrirModalFlotante(new FormularioGenerarResu(this));
        }
    }

    [RelayCommand]
    private void AbrirConstanciaEnvioResu(FilaTexto? fila)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (fila?.Id is { Length: > 0 } id)
        {
            TablaResu.Seleccionada = fila;
            ReporteEmitidoId = id;
            Canal.Operativo.UltimoReporteEmitidoId = id;
        }

        if (string.IsNullOrWhiteSpace(ReporteEmitidoId))
        {
            AvisarError("Seleccione una emisión RESU de la tabla para registrar su constancia.");
            return;
        }

        AbrirModalFlotante(new FormularioConstanciaEnvioResu(this), 620);
    }

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        var op = Canal.Operativo;
        PeriodoContableId = op.UltimoPeriodoContableId ?? string.Empty;
        var referencia = op.UltimoReporteEmitidoId;
        ReporteEmitidoId = _emisionesConsulta is null
            ? referencia ?? string.Empty
            : _emisionesConsulta.FirstOrDefault(id => IdentificadoresPrevencion.Iguales(id, referencia)) ?? string.Empty;
        _emisionGenerada = ReporteEmitidoId;
    }

    [RelayCommand]
    private Task ConsultarResuAsync(CancellationToken ct) =>
        LeerAsync(
            token => Cliente.ConsultarReportesResuAsync(
                new ConsultarReportesResuSolicitud { Estado = FiltroEstado },
                deadline: Plazo(),
                cancellationToken: token),
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                var reportes = r.Reportes;
                _emisionesConsulta = [.. reportes.Select(x => x.ReporteEmitidoId)];
                var emisionPrefijada = ReporteEmitidoId;
                _emisionGenerada = null;
                TablaResu.Cargar(reportes.Select(x => new FilaTexto(
                    $"Emisión v{x.Version}",
                    FechaVisible.Formatear(x.FechaCorte),
                    $"v{x.Version}{(x.EsNoResu ? " (NO RESU)" : string.Empty)}",
                    x.Registros.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    EtiquetaPrevencion.DeCodigo(x.Estado),
                    x.ReporteEmitidoId)));
                ResumenIndicadores = $"{r.Reportes.Count} emisión(es) · {r.Reportes.Count(x => !x.EsNoResu)} RESU · {r.Reportes.Count(x => x.EsNoResu)} NO RESU · {r.Reportes.Count(x => x.Estado == "ENVIADO")} enviada(s).";
                if (!string.IsNullOrWhiteSpace(emisionPrefijada))
                {
                    var vigente = reportes.FirstOrDefault(x =>
                        IdentificadoresPrevencion.Iguales(x.ReporteEmitidoId, emisionPrefijada));
                    if (vigente is null)
                    {
                        ReporteEmitidoId = string.Empty;
                        if (IdentificadoresPrevencion.Iguales(Canal.Operativo.UltimoReporteEmitidoId, emisionPrefijada))
                        {
                            Canal.Operativo.UltimoReporteEmitidoId = null;
                        }
                    }
                    else
                    {
                        ReporteEmitidoId = vigente.ReporteEmitidoId;
                        _emisionGenerada = vigente.ReporteEmitidoId;
                        Canal.Operativo.UltimoReporteEmitidoId = vigente.ReporteEmitidoId;
                    }
                }
                else if (reportes.FirstOrDefault() is { } primero)
                {
                    ReporteEmitidoId = primero.ReporteEmitidoId;
                    _emisionGenerada = primero.ReporteEmitidoId;
                    Canal.Operativo.UltimoReporteEmitidoId = primero.ReporteEmitidoId;
                }

                AvisarExito($"Se encontraron {r.Reportes.Count} emisión(es) RESU.");
            },
            "No se pudieron consultar los reportes RESU.",
            ct,
            LimpiarConsultaResu);

    [RelayCommand]
    private async Task GenerarResuAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(PeriodoContableId, out var periodo)
            || !FormatosOperativos.TryParseUuidOpcional(ReemplazaEmisionId, out var reemplaza))
        {
            AvisarError("Verifique el identificador del período contable y el identificador opcional de reemplazo.");
            return;
        }

        var solicitud = new GenerarResuSolicitud
        {
            PeriodoContableId = periodo.ToString("D"),
            ReemplazaEmisionId = reemplaza,
        };

        await EscribirAsync(
            "D11.GenerarResu",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.GenerarResuAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito ? null : ErrorPorDefecto(r.Error, "No se pudo generar el reporte RESU."),
            r =>
            {
                Canal.Operativo.UltimoReporteEmitidoId = r.ReporteEmitidoId;
                ReporteEmitidoId = r.ReporteEmitidoId;
                _emisionGenerada = r.ReporteEmitidoId;
                _nombreArchivo = string.IsNullOrWhiteSpace(r.NombreArchivoSugerido) ? $"resu-{r.Anio}-{r.Mes:00}.txt" : r.NombreArchivoSugerido;
                _contenidoArchivo = r.ContenidoArchivo ?? string.Empty;
                TablaLineas.Cargar(r.Lineas.Select(l => new FilaTexto(
                    l.Linea.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    l.TransaccionId,
                    l.SocioId,
                    FormatosOperativos.FormatearDolares(l.Valor?.Centavos ?? 0),
                    FormatosOperativos.FormatearDolares(l.UmbralAplicado?.Centavos ?? 0))));
                ResumenResu = $"Emisión · {(r.EsNoResu ? "NO RESU" : "RESU")} v{r.Version} · {r.Registros} registro(s) · Total {FormatosOperativos.FormatearDolares(r.TotalReportado?.Centavos ?? 0)} · SHA-256 {r.Sha256Archivo}.";
                CerrarFormularioFlotanteAlExito();
                AvisarExito("Reporte RESU generado localmente.");
            },
            ct);
    }

    [RelayCommand]
    private void SolicitarEnvioResu()
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!EsEmisionActual(ReporteEmitidoId) || !IdentificadoresPrevencion.TryParse(ReporteEmitidoId, out var reporte)
            || !FormatosOperativos.TryParseFechaIso(FechaEnvio, out var fechaEnvio)
            || string.IsNullOrWhiteSpace(AcuseRecibo)
            || !FormatosOperativos.TryParseUuidOpcional(AcuseArchivoId, out var archivoId))
        {
            AvisarError("Verifique identificador de emisión, fecha de envío (DD/MM/AAAA) y acuse de recibo.");
            return;
        }

        var solicitud = new RegistrarEnvioResuSolicitud
        {
            ReporteEmitidoId = reporte.ToString("D"),
            FechaEnvio = fechaEnvio,
            AcuseRecibo = AcuseRecibo.Trim(),
            Rechazado = Rechazado,
            AcuseArchivoId = archivoId,
        };

        Confirmar(
            "Registrar constancia manual de RESU",
            $"Se registrará el envío {(Rechazado ? "rechazado" : "recibido")} de la emisión seleccionada el {FechaVisible.Formatear(fechaEnvio)}. Esta acción no transmite reportes a la UAFE.",
            "Registrar envío",
            ct =>
            {
                if (!EsEmisionActual(solicitud.ReporteEmitidoId) || !IdentificadoresPrevencion.Iguales(solicitud.ReporteEmitidoId, ReporteEmitidoId)
                    || solicitud.AcuseRecibo != AcuseRecibo.Trim() || solicitud.Rechazado != Rechazado
                    || !FormatosOperativos.TryParseFechaIso(FechaEnvio, out var fechaActual) || fechaActual != solicitud.FechaEnvio
                    || !FormatosOperativos.TryParseUuidOpcional(AcuseArchivoId, out var acuseActual) || acuseActual != solicitud.AcuseArchivoId
               )
                {
                    AvisarError("Los datos cambiaron. Revise la operación y confirme nuevamente.");
                    return Task.CompletedTask;
                }

                return EscribirAsync(
                    "D11.RegistrarEnvioResu",
                    (id, token) =>
                    {
                        solicitud.ComandoId = id;
                        return Cliente.RegistrarEnvioResuAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                    },
                    static r => r.Exito ? null : ErrorPorDefecto(r.Error, "No se pudo registrar el envío del RESU."),
                    r =>
                    {
                        ResumenResu = $"Emisión · Estado {EtiquetaPrevencion.DeCodigo(r.Estado)} · Acuse {r.AcuseRecibo} · En plazo: {(r.DentroDePlazo ? "Sí" : "No")}.";
                        CerrarFormularioFlotanteAlExito();
                        AvisarExito("Constancia manual de envío RESU registrada.");
                    },
                    ct);
            });
    }

    [RelayCommand]
    private Task GuardarArchivoResuAsync(CancellationToken ct) =>
        _contenidoArchivo.Length == 0
            ? Task.CompletedTask
            : GuardarArchivoResuConCancelacionAsync(ct);

    private async Task GuardarArchivoResuConCancelacionAsync(CancellationToken ct)
    {
        try
        {
            await GuardarArchivoAsync(_nombreArchivo, Encoding.UTF8.GetBytes(_contenidoArchivo), ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Cancelar el selector de destino no es un error de guardado.
        }
    }

    private bool EsEmisionActual(string id) =>
        IdentificadoresPrevencion.Iguales(id, _emisionGenerada)
            || IdentificadoresPrevencion.Iguales(id, TablaResu.Seleccionada?.Id);

    partial void OnReporteEmitidoIdChanged(string value)
    {
        _emisionGenerada = null;
        GuardarArchivoResuCommand.Cancel();
        _contenidoArchivo = string.Empty;
        ResumenResu = string.Empty;
        TablaLineas.Limpiar();
    }

    partial void OnFiltroEstadoChanged(string value)
    {
        CancelarConsultaActiva(ConsultarResuCommand, GuardarArchivoResuCommand);
        _emisionGenerada = null;
        LimpiarConsultaResu();
    }

    private void LimpiarConsultaResu()
    {
        _emisionesConsulta = null;
        TablaResu.Limpiar();
        ResumenIndicadores = string.Empty;
        _emisionGenerada = null;
    }

    internal void AlDesmontarVista() =>
        CancelarConsultaActiva(ConsultarResuCommand, GuardarArchivoResuCommand);

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        CancelarConsultaActiva(ConsultarResuCommand, GuardarArchivoResuCommand);
    }

    protected override void AlLiberar()
    {
        CancelarConsultaActiva(ConsultarResuCommand, GuardarArchivoResuCommand);
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        FiltroEstado = PeriodoContableId = ReemplazaEmisionId = ReporteEmitidoId =
            FechaEnvio = AcuseRecibo = AcuseArchivoId = string.Empty;
        _emisionGenerada = null;
        Rechazado = false;
        _contenidoArchivo = string.Empty;
        _nombreArchivo = "resu.txt";
        ResumenResu = string.Empty;
        LimpiarConsultaResu();
        TablaLineas.Limpiar();
    }
}
