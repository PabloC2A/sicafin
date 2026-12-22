using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.PrevencionLavado;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Formulario modal para revisar o cerrar una alerta de lavado.</summary>
public sealed record FormularioGestionAlertaLavado(PantallaAlertasLavadoViewModel Pantalla);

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

    public IReadOnlyList<OpcionPrevencion> EstadosFiltro { get; } = [new("", "Todos"), new("ABIERTA", "Abierta"), new("EN_REVISION", "En revisión"), new("CERRADA", "Cerrada")];

    public IReadOnlyList<OpcionContrato> Decisiones { get; } =
    [
        OpcionContrato.De(DecisionAlertaLavadoContrato.DecisionAlertaLavadoNoEspecificada, "Todas / sin decisión"),
        OpcionContrato.De(DecisionAlertaLavadoContrato.DecisionAlertaLavadoDescartar, "Descartar"),
        OpcionContrato.De(DecisionAlertaLavadoContrato.DecisionAlertaLavadoSeguimiento, "Seguimiento"),
        OpcionContrato.De(DecisionAlertaLavadoContrato.DecisionAlertaLavadoReportar, "Reportar ROS"),
    ];

    public TablaTextoViewModel TablaAlertas { get; } = new("REFERENCIA", "FECHA", "MONTO", "ESTADO", "DECISIÓN");

    [ObservableProperty] public partial int TotalAlertasConsulta { get; private set; }
    [ObservableProperty] public partial int AlertasAbiertasConsulta { get; private set; }
    [ObservableProperty] public partial int AlertasEnRevisionConsulta { get; private set; }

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
    [ObservableProperty] public partial OpcionContrato? FiltroDecision { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenAlertaLavado))]
    public partial string AlertaLavadoId { get; set; } = string.Empty;

    [ObservableProperty] public partial string Analisis { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionContrato? DecisionCierre { get; set; }
    [ObservableProperty] public partial string ResumenAlerta { get; private set; } = string.Empty;

    public string ResumenAlertaLavado => string.IsNullOrWhiteSpace(AlertaLavadoId)
        ? "Sin alerta seleccionada."
        : $"Alerta seleccionada (referencia {FormatosOperativos.FormatearReferencia(AlertaLavadoId, FormatosOperativos.EstiloReferencia.CompactaConElipsis)}).";

    protected override Task CargarInicialAlAbrirAsync(CancellationToken ct) =>
        UsuarioActualId is not null && !ct.IsCancellationRequested && ConsultarAlertasCommand.CanExecute(null)
            ? ConsultarAlertasCommand.ExecuteAsync(null)
            : Task.CompletedTask;

    [RelayCommand]
    private void AbrirGestionAlerta(FilaTexto? fila)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (fila?.Id is { Length: > 0 } id)
        {
            TablaAlertas.Seleccionada = fila;
            AlertaLavadoId = id;
            Canal.Operativo.UltimaAlertaLavadoId = id;
        }

        if (string.IsNullOrWhiteSpace(AlertaLavadoId))
        {
            AvisarError("Seleccione una alerta de la tabla para revisar o cerrar.");
            return;
        }

        AbrirModalFlotante(new FormularioGestionAlertaLavado(this), 620);
    }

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
                TotalAlertasConsulta = r.Alertas.Count;
                AlertasAbiertasConsulta = r.Alertas.Count(a => a.Estado == "ABIERTA");
                AlertasEnRevisionConsulta = r.Alertas.Count(a => a.Estado == "EN_REVISION");
                TablaAlertas.Cargar(r.Alertas.Select(a => new FilaTexto(
                    $"Alerta {FormatosOperativos.FormatearReferencia(a.AlertaLavadoId, FormatosOperativos.EstiloReferencia.CompactaConElipsis)}",
                    FechaVisible.Formatear(a.Fecha),
                    FormatosOperativos.FormatearDolares(a.Monto?.Centavos ?? 0),
                    EtiquetaPrevencion.DeCodigo(a.Estado),
                    EtiquetaPrevencion.DeCodigo(a.Decision),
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
            LimpiarConsultaAlertas);

    [RelayCommand]
    private async Task RevisarAlertaAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!IdentificadoresPrevencion.TryParse(AlertaLavadoId, out var alerta) || string.IsNullOrWhiteSpace(Analisis))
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
                ResumenAlerta = $"Alerta de referencia {FormatosOperativos.FormatearReferencia(r.AlertaLavadoId, FormatosOperativos.EstiloReferencia.CompactaConElipsis)} · Estado {EtiquetaPrevencion.DeCodigo(r.Estado)} · Revisión {FechaVisible.Formatear(r.FechaRevision)}.";
                CerrarFormularioFlotanteAlExito();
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

        if (!IdentificadoresPrevencion.TryParse(AlertaLavadoId, out var alerta)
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
            $"Se cerrará la alerta de referencia {FormatosOperativos.FormatearReferencia(solicitud.AlertaLavadoId, FormatosOperativos.EstiloReferencia.CompactaConElipsis)} con decisión {decision.Etiqueta}.",
            "Cerrar alerta",
            ct =>
            {
                if (!IdentificadoresPrevencion.Iguales(solicitud.AlertaLavadoId, AlertaLavadoId) || solicitud.Analisis != Analisis.Trim()
                    || DecisionCierre?.Como<DecisionAlertaLavadoContrato>() != solicitud.Decision)
                {
                    AvisarError("Los datos cambiaron. Revise la operación y confirme nuevamente.");
                    return Task.CompletedTask;
                }

                return EscribirAsync(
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
                        ResumenAlerta = $"Alerta de referencia {FormatosOperativos.FormatearReferencia(r.AlertaLavadoId, FormatosOperativos.EstiloReferencia.CompactaConElipsis)} · Estado {EtiquetaPrevencion.DeCodigo(r.Estado)} · Decisión {EtiquetaPrevencion.DeCodigo(r.Decision)} · Plazo ROS {r.PlazoRosDiasTermino} día(s) término.";
                        CerrarFormularioFlotanteAlExito();
                        AvisarExito("Alerta cerrada.");
                    },
                    ct);
            });
    }

    partial void OnFiltroEstadoChanged(string value) => InvalidarFiltroAlertas();
    partial void OnFiltroDecisionChanged(OpcionContrato? value) => InvalidarFiltroAlertas();

    private void InvalidarFiltroAlertas()
    {
        CancelarConsultaActiva(ConsultarAlertasCommand);
        LimpiarConsultaAlertas();
    }

    private void LimpiarConsultaAlertas()
    {
        TablaAlertas.Limpiar();
        TotalAlertasConsulta = AlertasAbiertasConsulta = AlertasEnRevisionConsulta = 0;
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
        LimpiarConsultaAlertas();
    }
}
