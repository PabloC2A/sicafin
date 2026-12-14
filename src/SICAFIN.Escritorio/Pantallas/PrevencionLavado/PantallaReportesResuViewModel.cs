using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.PrevencionLavado;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Contratos.Comun;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Formulario modal para generar un reporte RESU local por período contable.</summary>
public sealed record FormularioGenerarResu(PantallaReportesResuViewModel Pantalla);

/// <summary>Generación local de RESU / NO RESU y constancia manual de envío.</summary>
public sealed partial class PantallaReportesResuViewModel : PantallaOperativaViewModel, IPantalla
{
    /// <inheritdoc />
    private string _nombreArchivo = "resu.txt";
    private string _contenidoArchivo = string.Empty;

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

    public IReadOnlyList<string> EstadosFiltro { get; } = [string.Empty, "GENERADO", "ENVIADO", "RECHAZADO"];

    public TablaTextoViewModel TablaResu { get; } = new("EMISIÓN", "CORTE", "VERSIÓN", "REGISTROS", "ESTADO");
    public TablaTextoViewModel TablaLineas { get; } = new("LÍNEA", "TRANSACCIÓN", "SOCIO", "VALOR", "UMBRAL");

    [ObservableProperty] public partial string FiltroEstado { get; set; } = string.Empty;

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
        "Sin período contable vinculado. Usa Precargar desde sesión.",
        "Período contable vinculado");

    public string ResumenReemplazaEmision => FormatearResumenOpcional(
        ReemplazaEmisionId,
        "Sin emisión anterior reemplazada (opcional).",
        "Emisión a reemplazar");

    public string ResumenReporteEmitido => FormatearResumenOpcional(
        ReporteEmitidoId,
        "Sin emisión seleccionada. Elige una fila de la tabla o usa Precargar desde sesión.",
        "Emisión RESU seleccionada");

    public string ResumenAcuseArchivo => FormatearResumenOpcional(
        AcuseArchivoId,
        "Sin archivo de acuse adjunto (opcional).",
        "Archivo de acuse");

    private static string FormatearResumenOpcional(string valor, string vacio, string etiqueta) =>
        string.IsNullOrWhiteSpace(valor) ? vacio : $"{etiqueta} ({valor.Trim()}).";

    [RelayCommand]
    private void AbrirGenerarResu()
    {
        if (PuedeEscribir)
        {
            AbrirModalFlotante(new FormularioGenerarResu(this));
        }
    }

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        var op = Canal.Operativo;
        PeriodoContableId = op.UltimoPeriodoContableId ?? string.Empty;
        ReporteEmitidoId = op.UltimoReporteEmitidoId ?? string.Empty;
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
                TablaResu.Cargar(r.Reportes.Select(x => new FilaTexto(
                    x.ReporteEmitidoId,
                    FechaVisible.Formatear(x.FechaCorte),
                    $"v{x.Version}{(x.EsNoResu ? " (NO RESU)" : string.Empty)}",
                    x.Registros.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    x.Estado,
                    x.ReporteEmitidoId)));
                if (r.Reportes.FirstOrDefault() is { } primero && string.IsNullOrWhiteSpace(ReporteEmitidoId))
                {
                    ReporteEmitidoId = primero.ReporteEmitidoId;
                    Canal.Operativo.UltimoReporteEmitidoId = primero.ReporteEmitidoId;
                }

                AvisarExito($"Se encontraron {r.Reportes.Count} emisión(es) RESU.");
            },
            "No se pudieron consultar los reportes RESU.",
            ct,
            TablaResu.Limpiar);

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
                _nombreArchivo = string.IsNullOrWhiteSpace(r.NombreArchivoSugerido) ? $"resu-{r.Anio}-{r.Mes:00}.txt" : r.NombreArchivoSugerido;
                _contenidoArchivo = r.ContenidoArchivo ?? string.Empty;
                TablaLineas.Cargar(r.Lineas.Select(l => new FilaTexto(
                    l.Linea.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    l.TransaccionId,
                    l.SocioId,
                    FormatosOperativos.FormatearDolares(l.Valor?.Centavos ?? 0),
                    FormatosOperativos.FormatearDolares(l.UmbralAplicado?.Centavos ?? 0))));
                ResumenResu = $"Emisión {r.ReporteEmitidoId} · {(r.EsNoResu ? "NO RESU" : "RESU")} v{r.Version} · {r.Registros} registro(s) · Total {FormatosOperativos.FormatearDolares(r.TotalReportado?.Centavos ?? 0)} · SHA-256 {r.Sha256Archivo}.";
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

        if (!FormatosOperativos.TryParseUuid(ReporteEmitidoId, out var reporte)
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
            $"Se registrará el envío {(Rechazado ? "rechazado" : "recibido")} de la emisión {solicitud.ReporteEmitidoId} el {FechaVisible.Formatear(fechaEnvio)}. Esta acción no transmite reportes a la UAFE.",
            "Registrar envío",
            ct => EscribirAsync(
                "D11.RegistrarEnvioResu",
                (id, token) =>
                {
                    solicitud.ComandoId = id;
                    return Cliente.RegistrarEnvioResuAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                },
                static r => r.Exito ? null : ErrorPorDefecto(r.Error, "No se pudo registrar el envío del RESU."),
                r =>
                {
                    ResumenResu = $"Emisión {r.ReporteEmitidoId} · Estado {r.Estado} · Acuse {r.AcuseRecibo} · En plazo: {(r.DentroDePlazo ? "Sí" : "No")}.";
                    AvisarExito("Constancia manual de envío RESU registrada.");
                },
                ct));
    }

    [RelayCommand]
    private Task GuardarArchivoResuAsync(CancellationToken ct) =>
        _contenidoArchivo.Length == 0
            ? Task.CompletedTask
            : GuardarArchivoAsync(_nombreArchivo, Encoding.UTF8.GetBytes(_contenidoArchivo), ct);

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        CancelarConsultaActiva(ConsultarResuCommand);
    }

    protected override void AlLiberar()
    {
        CancelarConsultaActiva(ConsultarResuCommand);
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        FiltroEstado = PeriodoContableId = ReemplazaEmisionId = ReporteEmitidoId =
            FechaEnvio = AcuseRecibo = AcuseArchivoId = string.Empty;
        Rechazado = false;
        _contenidoArchivo = string.Empty;
        _nombreArchivo = "resu.txt";
        ResumenResu = string.Empty;
        TablaResu.Limpiar();
        TablaLineas.Limpiar();
    }
}
