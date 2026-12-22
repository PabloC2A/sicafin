using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Historial funcional de auditoría (Audit Trail) con filtros, verificación de cadena y exportación CSV.</summary>
public sealed partial class PantallaHistorialAuditoriaViewModel : PantallaOperativaViewModel, IPantalla
{
    private readonly Dictionary<string, EntradaHistorialAuditoriaContrato> _porId = new(StringComparer.Ordinal);

    public PantallaHistorialAuditoriaViewModel(CanalServicio canal) : base(canal) =>
        TablaEventos.FilaSeleccionada += SeleccionarFila;

    private void SeleccionarFila(FilaTexto fila)
    {
        if (string.IsNullOrWhiteSpace(fila.Id) || !_porId.TryGetValue(fila.Id, out var e))
        {
            return;
        }

        DetalleSeleccionado =
            $"Operación: {e.Modulo} · {e.Operacion} ({EtiquetaResultado(e.Resultado)})\n"
            + $"Actor: {e.NombreUsuario} | Dispositivo: {e.Dispositivo} ({e.Ip})\n"
            + $"Entidad: {e.Entidad} · {FormatosOperativos.FormatearReferencia(e.RecursoId)} | Fecha UTC: {e.FechaHoraUtc}\n"
            + (string.IsNullOrWhiteSpace(e.ReferenciaAutorizacion) ? string.Empty : $"Autorización externa: {e.ReferenciaAutorizacion}\n")
            + (string.IsNullOrWhiteSpace(e.ComprobanteCodigo) ? string.Empty : $"Comprobante contable: {e.ComprobanteCodigo}\n")
            + (string.IsNullOrWhiteSpace(e.Motivo) ? string.Empty : $"Motivo: {e.Motivo}\n")
            + $"Resumen: {e.DetalleResumen}";
    }

    public string Titulo => "Historial de auditoría";
    public string Modulo => "Historial de auditoría";
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.AuditoriaConsultar];

    private ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient Cliente =>
        Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>();

    public IReadOnlyList<string> ResultadosFiltro { get; } = ["Todos", "Éxito", "Rechazado", "Revertido"];

    private static string EtiquetaResultado(string codigo) => codigo switch
    {
        "EXITO" => "Éxito",
        "RECHAZADO" => "Rechazado",
        "REVERTIDO" => "Revertido",
        _ => "No especificado"
    };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SinEventos))]
    public partial bool HistorialConsultado { get; private set; }
    public int TotalEventos => TablaEventos.Paginador.TotalRegistros;
    public bool SinEventos => HistorialConsultado && TotalEventos == 0;

    public TablaTextoViewModel TablaEventos { get; } = new("FECHA UTC", "USUARIO", "MÓDULO / OPERACIÓN", "RESULTADO", "RESUMEN");

    [ObservableProperty] public partial string ModuloFiltro { get; set; } = string.Empty;
    [ObservableProperty] public partial string OperacionFiltro { get; set; } = string.Empty;
    [ObservableProperty] public partial string EntidadFiltro { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResultadoFiltro { get; set; } = "Todos";
    [ObservableProperty] public partial string EstadoIntegridadTexto { get; private set; } = string.Empty;
    [ObservableProperty] public partial string DetalleSeleccionado { get; private set; } = string.Empty;
    [ObservableProperty] public partial string ConfirmacionExportacion { get; private set; } = string.Empty;

    /// <inheritdoc />
    protected override Task CargarInicialAlAbrirAsync(CancellationToken ct) => ConsultarHistorialAsync(ct);

    [RelayCommand]
    private Task ConsultarHistorialAsync(CancellationToken ct)
    {
        return LeerAsync(
            token =>
            {
                LimpiarHistorial();
                return Cliente.ConsultarHistorialAuditoriaAsync(
                    ConstruirSolicitud(200),
                    deadline: Plazo(20),
                    cancellationToken: token);
            },
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                _porId.Clear();
                foreach (var item in r.Entradas)
                {
                    _porId[item.EventoOperacionId] = item;
                }

                TablaEventos.Cargar(r.Entradas.Select(e => new FilaTexto(
                    e.FechaHoraUtc,
                    e.NombreUsuario,
                    $"{e.Modulo} · {e.Operacion}",
                    EtiquetaResultado(e.Resultado),
                    string.IsNullOrWhiteSpace(e.DetalleResumen) ? e.Entidad : e.DetalleResumen,
                    e.EventoOperacionId)));
                HistorialConsultado = true;
                OnPropertyChanged(nameof(TotalEventos));
                OnPropertyChanged(nameof(SinEventos));
                AvisarExito($"Se encontraron {r.Entradas.Count} eventos en el historial de auditoría.");
            },
            "No se pudo consultar el historial de auditoría.",
            ct, LimpiarHistorial);
    }

    [RelayCommand]
    private Task VerificarIntegridadAsync(CancellationToken ct) =>
        LeerAsync(
            token => Cliente.VerificarIntegridadHistorialAuditoriaAsync(
                new VerificarIntegridadHistorialAuditoriaSolicitud(),
                deadline: Plazo(30),
                cancellationToken: token),
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                EstadoIntegridadTexto = r.CadenaIntegra
                    ? $"Cadena criptográfica íntegra (0 rupturas). Verificado UTC: {r.VerificadoEnUtc}."
                    : $"ALERTA: se detectaron {r.RupturasDetectadas} rupturas en la cadena de auditoría ({r.VerificadoEnUtc}).";
                if (r.CadenaIntegra)
                {
                    AvisarExito(EstadoIntegridadTexto);
                }
                else
                {
                    AvisarError(EstadoIntegridadTexto);
                }
            },
            "No se pudo verificar la integridad de la cadena de auditoría.",
            ct);

    [RelayCommand]
    private async Task ExportarCsvAsync(CancellationToken ct)
    {
        ConfirmacionExportacion = string.Empty;
        string? contenidoCsv = null;
        await LeerAsync(
            token => Cliente.ExportarHistorialAuditoriaCsvAsync(
                ConstruirSolicitud(500),
                deadline: Plazo(30),
                cancellationToken: token),
            static r => r.Exito,
            static r => r.Error,
            r => contenidoCsv = r.ContenidoCsv,
            "No se pudo exportar el historial de auditoría.",
            ct);

        if (contenidoCsv is not null && !ct.IsCancellationRequested)
        {
            var bytes = Encoding.UTF8.GetBytes(contenidoCsv);
            var nombre = $"historial-auditoria-{Canal.Reloj.GetUtcNow():yyyyMMdd-HHmmss}.csv";
            if (await GuardarArchivoConResultadoAsync(nombre, bytes, ct))
            {
                ConfirmacionExportacion = "auditoria-csv";
            }
        }
    }

    private void LimpiarHistorial()
    {
        _porId.Clear();
        TablaEventos.Limpiar();
        DetalleSeleccionado = string.Empty;
        HistorialConsultado = false;
        OnPropertyChanged(nameof(TotalEventos));
        OnPropertyChanged(nameof(SinEventos));
    }

    private void InvalidarFiltros()
    {
        CancelarConsultaActiva(ConsultarHistorialCommand, ExportarCsvCommand, VerificarIntegridadCommand);
        LimpiarHistorial();
        EstadoIntegridadTexto = string.Empty;
    }

    partial void OnModuloFiltroChanged(string value) => InvalidarFiltros();
    partial void OnOperacionFiltroChanged(string value) => InvalidarFiltros();
    partial void OnEntidadFiltroChanged(string value) => InvalidarFiltros();
    partial void OnResultadoFiltroChanged(string value) => InvalidarFiltros();

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        InvalidarFiltros();
    }

    protected override void AlLiberar()
    {
        InvalidarFiltros();
        TablaEventos.FilaSeleccionada -= SeleccionarFila;
        base.AlLiberar();
    }

    private ConsultarHistorialAuditoriaSolicitud ConstruirSolicitud(int limite) => new()
    {
        Modulo = ModuloFiltro.Trim(),
        Operacion = OperacionFiltro.Trim(),
        Entidad = EntidadFiltro.Trim(),
        Resultado = ResultadoFiltro switch { "Éxito" => "EXITO", "Rechazado" => "RECHAZADO", "Revertido" => "REVERTIDO", _ => string.Empty },
        Limite = limite,
    };
}
