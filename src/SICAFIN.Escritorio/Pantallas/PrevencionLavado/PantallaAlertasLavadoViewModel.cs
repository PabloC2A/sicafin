using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.PrevencionLavado;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Contratos.Comun;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Consulta, revisión y cierre de alertas de lavado de activos.</summary>
public sealed partial class PantallaAlertasLavadoViewModel : PantallaOperativaViewModel, IPantalla
{
    /// <inheritdoc />
    public PantallaAlertasLavadoViewModel(CanalServicio canal) : base(canal)
    {
        TablaAlertas.FilaSeleccionada += fila =>
        {
            if (fila.Id is { Length: > 0 } id)
            {
                AlertaLavadoId = id;
                Canal.Operativo.UltimaAlertaLavadoId = id;
            }
        };
    }

    /// <inheritdoc />
    public string Titulo => "Alertas de lavado";

    /// <inheritdoc />
    public string Modulo => "Cumplimiento";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.AnalizarAlerta];


    private ServicioPrevencionDeLavado.ServicioPrevencionDeLavadoClient Cliente =>
        Canal.Cliente<ServicioPrevencionDeLavado.ServicioPrevencionDeLavadoClient>();

    public IReadOnlyList<string> EstadosFiltro { get; } = [string.Empty, "ABIERTA", "EN_REVISION", "CERRADA"];

    public IReadOnlyList<OpcionContrato> Decisiones { get; } =
    [
        OpcionContrato.De(DecisionAlertaLavadoContrato.DecisionAlertaLavadoNoEspecificada, "Todas / sin decisión"),
        OpcionContrato.De(DecisionAlertaLavadoContrato.DecisionAlertaLavadoDescartar, "Descartar"),
        OpcionContrato.De(DecisionAlertaLavadoContrato.DecisionAlertaLavadoSeguimiento, "Seguimiento"),
        OpcionContrato.De(DecisionAlertaLavadoContrato.DecisionAlertaLavadoReportar, "Reportar ROS"),
    ];

    public TablaTextoViewModel TablaAlertas { get; } = new("ALERTA", "FECHA", "MONTO", "ESTADO", "DECISIÓN");

    [ObservableProperty] public partial string FiltroEstado { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionContrato? FiltroDecision { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenAlertaLavado))]
    public partial string AlertaLavadoId { get; set; } = string.Empty;

    [ObservableProperty] public partial string Analisis { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionContrato? DecisionCierre { get; set; }
    [ObservableProperty] public partial string ResumenAlerta { get; private set; } = string.Empty;

    public string ResumenAlertaLavado => string.IsNullOrWhiteSpace(AlertaLavadoId)
        ? "Sin alerta seleccionada. Elige una fila de la tabla o usa Precargar desde sesión."
        : $"Alerta de lavado seleccionada ({AlertaLavadoId.Trim()}).";

    [RelayCommand]
    private void PrecargarDesdeSesion() =>
        AlertaLavadoId = Canal.Operativo.UltimaAlertaLavadoId ?? string.Empty;

    [RelayCommand]
    private Task ConsultarAlertasAsync(CancellationToken ct) =>
        LeerAsync(
            token => Cliente.ConsultarAlertasLavadoAsync(
                new ConsultarAlertasLavadoSolicitud
                {
                    Estado = FiltroEstado,
                    Decision = FiltroDecision?.Como<DecisionAlertaLavadoContrato>() ?? DecisionAlertaLavadoContrato.DecisionAlertaLavadoNoEspecificada,
                },
                deadline: Plazo(),
                cancellationToken: token),
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                TablaAlertas.Cargar(r.Alertas.Select(a => new FilaTexto(
                    a.AlertaLavadoId,
                    FechaVisible.Formatear(a.Fecha),
                    FormatosOperativos.FormatearDolares(a.Monto?.Centavos ?? 0),
                    a.Estado,
                    a.Decision,
                    a.AlertaLavadoId)));
                if (r.Alertas.FirstOrDefault() is { } primera && string.IsNullOrWhiteSpace(AlertaLavadoId))
                {
                    AlertaLavadoId = primera.AlertaLavadoId;
                    Canal.Operativo.UltimaAlertaLavadoId = primera.AlertaLavadoId;
                }

                AvisarExito($"Se encontraron {r.Alertas.Count} alerta(s) de lavado.");
            },
            "No se pudieron consultar las alertas de lavado.",
            ct,
            TablaAlertas.Limpiar);

    [RelayCommand]
    private async Task RevisarAlertaAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(AlertaLavadoId, out var alerta) || string.IsNullOrWhiteSpace(Analisis))
        {
            AvisarError("Ingrese el identificador de la alerta y el análisis de revisión.");
            return;
        }

        var solicitud = new RevisarAlertaSolicitud
        {
            AlertaLavadoId = alerta.ToString("D"),
            Analisis = Analisis.Trim(),
        };

        await EscribirAsync(
            "D11.RevisarAlerta",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.RevisarAlertaAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito ? null : ErrorPorDefecto(r.Error, "No se pudo revisar la alerta."),
            r =>
            {
                Canal.Operativo.UltimaAlertaLavadoId = r.AlertaLavadoId;
                ResumenAlerta = $"Alerta {r.AlertaLavadoId} · Estado {r.Estado} · Revisión {FechaVisible.Formatear(r.FechaRevision)}.";
                AvisarExito("Revisión de alerta registrada.");
            },
            ct);
    }

    [RelayCommand]
    private void SolicitarCierre()
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(AlertaLavadoId, out var alerta)
            || DecisionCierre is not { Valor: > 0 } decision
            || string.IsNullOrWhiteSpace(Analisis))
        {
            AvisarError("Ingrese identificador de alerta, decisión distinta de vacía y análisis de cierre.");
            return;
        }

        var solicitud = new CerrarAlertaSolicitud
        {
            AlertaLavadoId = alerta.ToString("D"),
            Decision = decision.Como<DecisionAlertaLavadoContrato>(),
            Analisis = Analisis.Trim(),
        };

        Confirmar(
            "Cerrar alerta de lavado",
            $"Se cerrará la alerta {solicitud.AlertaLavadoId} con decisión {decision.Etiqueta}.",
            "Cerrar alerta",
            ct => EscribirAsync(
                "D11.CerrarAlerta",
                (id, token) =>
                {
                    solicitud.ComandoId = id;
                    return Cliente.CerrarAlertaAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                },
                static r => r.Exito ? null : ErrorPorDefecto(r.Error, "No se pudo cerrar la alerta."),
                r =>
                {
                    Canal.Operativo.UltimaAlertaLavadoId = r.AlertaLavadoId;
                    ResumenAlerta = $"Alerta {r.AlertaLavadoId} · Estado {r.Estado} · Decisión {r.Decision} · Plazo ROS {r.PlazoRosDiasTermino} día(s) término.";
                    AvisarExito("Alerta cerrada.");
                },
                ct));
    }

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        CancelarConsultaActiva(ConsultarAlertasCommand);
    }

    protected override void AlLiberar()
    {
        CancelarConsultaActiva(ConsultarAlertasCommand);
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        FiltroEstado = AlertaLavadoId = Analisis = ResumenAlerta = string.Empty;
        FiltroDecision = DecisionCierre = null;
        TablaAlertas.Limpiar();
    }
}
