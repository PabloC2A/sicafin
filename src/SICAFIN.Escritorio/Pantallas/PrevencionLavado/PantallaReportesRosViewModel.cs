using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.PrevencionLavado;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Formulario lateral para generar un expediente ROS local.</summary>
public sealed record FormularioGenerarRos(PantallaReportesRosViewModel Pantalla);

/// <summary>Generación local del expediente ROS y registro de constancia manual ante la UAFE.</summary>
public sealed partial class PantallaReportesRosViewModel : PantallaOperativaViewModel, IPantalla
{
    /// <inheritdoc />
    protected override bool PermiteLecturaAuditor => true;
    private string _nombreSugerido = "ros.txt";
    private string _contenidoExpediente = string.Empty;

    public PantallaReportesRosViewModel(CanalServicio canal) : base(canal)
    {
        TablaRos.FilaSeleccionada += fila =>
        {
            if (fila.Id is { Length: > 0 } id)
            {
                RosId = id;
                Canal.Operativo.UltimoRosId = id;
            }
        };
    }

    /// <inheritdoc />
    public string Titulo => "Reportes ROS";

    /// <inheritdoc />
    public string Modulo => "Cumplimiento";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = ["d11.generar_ros_y_registrar_su_envio_manual"];

    internal override string RolRequerido => "OFICIAL_CUMPLIMIENTO";

    private ServicioPrevencionDeLavado.ServicioPrevencionDeLavadoClient Cliente =>
        Canal.Cliente<ServicioPrevencionDeLavado.ServicioPrevencionDeLavadoClient>();

    public IReadOnlyList<string> FiltrosEnvio { get; } = [string.Empty, "PENDIENTE", "ENVIADO"];

    public TablaTextoViewModel TablaRos { get; } = new("ROS", "CONOCIMIENTO", "ENVÍO", "NÚMERO UAFE", "ESTADO");

    [ObservableProperty] public partial string FiltroEnvio { get; set; } = string.Empty;
    [ObservableProperty] public partial string AlertaLavadoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaConocimiento { get; set; } = string.Empty;
    [ObservableProperty] public partial string SesionComiteId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ReporteEmitidoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ContraparteId { get; set; } = string.Empty;
    [ObservableProperty] public partial string SenalId { get; set; } = string.Empty;
    [ObservableProperty] public partial string MontoManualTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string MotivoManual { get; set; } = string.Empty;
    [ObservableProperty] public partial string AnalisisManual { get; set; } = string.Empty;

    [ObservableProperty] public partial string RosId { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaEnvio { get; set; } = string.Empty;
    [ObservableProperty] public partial string NumeroUafe { get; set; } = string.Empty;
    [ObservableProperty] public partial string EnvioSesionComiteId { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TieneArchivoLocal))]
    public partial string ResumenRos { get; private set; } = string.Empty;

    /// <summary>Indica si existe un expediente ROS generado disponible para guardar en disco.</summary>
    public bool TieneArchivoLocal => _contenidoExpediente.Length > 0;

    [RelayCommand]
    private void AbrirGenerarRos()
    {
        if (PuedeEscribir)
        {
            AbrirDrawerFlotante(new FormularioGenerarRos(this));
        }
    }

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        var op = Canal.Operativo;
        AlertaLavadoId = op.UltimaAlertaLavadoId ?? string.Empty;
        ContraparteId = op.UltimaContraparteId ?? string.Empty;
        RosId = op.UltimoRosId ?? string.Empty;
    }

    [RelayCommand]
    private Task ConsultarRosAsync(CancellationToken ct) =>
        LeerAsync(
            token => Cliente.ConsultarReportesRosAsync(
                new ConsultarReportesRosSolicitud { FiltroEnvio = FiltroEnvio },
                deadline: Plazo(),
                cancellationToken: token),
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                TablaRos.Cargar(r.Reportes.Select(x => new FilaTexto(
                    x.RosId,
                    FechaVisible.Formatear(x.FechaConocimiento),
                    FechaVisible.Formatear(x.FechaEnvio),
                    x.NumeroUafe,
                    x.Enviado ? "Enviado" : "Pendiente",
                    x.RosId)));
                if (r.Reportes.FirstOrDefault() is { } primero && string.IsNullOrWhiteSpace(RosId))
                {
                    RosId = primero.RosId;
                    Canal.Operativo.UltimoRosId = primero.RosId;
                }

                AvisarExito($"Se encontraron {r.Reportes.Count} reporte(s) ROS.");
            },
            "No se pudieron consultar los reportes ROS.",
            ct,
            TablaRos.Limpiar);

    [RelayCommand]
    private async Task ReportarRosAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuidOpcional(AlertaLavadoId, out var alerta)
            || !FormatosOperativos.TryParseFechaIsoOpcional(FechaConocimiento, out var fecha)
            || !FormatosOperativos.TryParseUuidOpcional(SesionComiteId, out var sesion)
            || !FormatosOperativos.TryParseUuidOpcional(ReporteEmitidoId, out var reporteEmitido)
            || !FormatosOperativos.TryParseUuidOpcional(ContraparteId, out var contraparte)
            || !FormatosOperativos.TryParseUuidOpcional(SenalId, out var senal))
        {
            AvisarError("Verifique los identificadores opcionales y la fecha de conocimiento (DD/MM/AAAA).");
            return;
        }

        var solicitud = new ReportarRosSolicitud
        {
            AlertaLavadoId = alerta,
            FechaConocimiento = fecha,
            SesionComiteId = sesion,
            ReporteEmitidoId = reporteEmitido,
            ContraparteId = contraparte,
            SenalId = senal,
            MotivoManual = MotivoManual.Trim(),
            AnalisisManual = AnalisisManual.Trim(),
        };
        if (!string.IsNullOrWhiteSpace(MontoManualTexto))
        {
            if (!FormatosOperativos.TryParseCentavos(MontoManualTexto, out var monto))
            {
                AvisarError("El monto manual debe ser un importe positivo en dólares.");
                return;
            }

            solicitud.Monto = new Dinero { Centavos = monto };
        }

        await EscribirAsync(
            "D11.ReportarRos",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.ReportarRosAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito ? null : ErrorPorDefecto(r.Error, "No se pudo generar el ROS."),
            r =>
            {
                Canal.Operativo.UltimoRosId = r.RosId;
                RosId = r.RosId;
                _nombreSugerido = string.IsNullOrWhiteSpace(r.NombreArchivoSugerido) ? $"ros-{r.RosId}.txt" : r.NombreArchivoSugerido;
                _contenidoExpediente = r.ContenidoExpediente ?? string.Empty;
                ResumenRos = $"ROS {r.RosId} generado · Límite de envío {FechaVisible.Formatear(r.FechaLimiteEnvio)} ({r.PlazoRosDiasTermino} días término) · Archivo {_nombreSugerido} · SHA-256 {r.Sha256Archivo}.";
                CerrarFormularioFlotanteAlExito();
                AvisarExito("Expediente ROS generado localmente.");
            },
            ct);
    }

    [RelayCommand]
    private void SolicitarEnvioRos()
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(RosId, out var ros)
            || !FormatosOperativos.TryParseFechaIso(FechaEnvio, out var fechaEnvio)
            || string.IsNullOrWhiteSpace(NumeroUafe)
            || !FormatosOperativos.TryParseUuidOpcional(EnvioSesionComiteId, out var sesion))
        {
            AvisarError("Verifique identificador de ROS, fecha de envío (DD/MM/AAAA) y número UAFE.");
            return;
        }

        var solicitud = new RegistrarEnvioRosSolicitud
        {
            RosId = ros.ToString("D"),
            FechaEnvio = fechaEnvio,
            NumeroUafe = NumeroUafe.Trim(),
            SesionComiteId = sesion,
        };

        Confirmar(
            "Registrar constancia manual de ROS",
            $"Se registrará la constancia manual de envío del ROS {solicitud.RosId} con fecha {FechaVisible.Formatear(fechaEnvio)} y comprobante UAFE {solicitud.NumeroUafe}. Esta acción no transmite datos a la UAFE.",
            "Registrar envío",
            ct => EscribirAsync(
                "D11.RegistrarEnvioRos",
                (id, token) =>
                {
                    solicitud.ComandoId = id;
                    return Cliente.RegistrarEnvioRosAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                },
                static r => r.Exito ? null : ErrorPorDefecto(r.Error, "No se pudo registrar el envío del ROS."),
                r =>
                {
                    ResumenRos = $"ROS {r.RosId} · Constancia manual registrada el {FechaVisible.Formatear(r.FechaEnvio)} · N.º UAFE {r.NumeroUafe} · En plazo: {(r.DentroDePlazo ? "Sí" : "No")}.";
                    AvisarExito("Constancia manual de envío ROS registrada.");
                },
                ct));
    }

    [RelayCommand]
    private Task GuardarExpedienteAsync(CancellationToken ct) =>
        _contenidoExpediente.Length == 0
            ? Task.CompletedTask
            : GuardarArchivoAsync(_nombreSugerido, Encoding.UTF8.GetBytes(_contenidoExpediente), ct);

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        CancelarConsultaActiva(ConsultarRosCommand);
    }

    protected override void AlLiberar()
    {
        CancelarConsultaActiva(ConsultarRosCommand);
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        FiltroEnvio = AlertaLavadoId = FechaConocimiento = SesionComiteId = ReporteEmitidoId =
            ContraparteId = SenalId = MontoManualTexto = MotivoManual = AnalisisManual =
            RosId = FechaEnvio = NumeroUafe = EnvioSesionComiteId = string.Empty;
        _contenidoExpediente = string.Empty;
        _nombreSugerido = "ros.txt";
        ResumenRos = string.Empty;
        TablaRos.Limpiar();
    }
}
