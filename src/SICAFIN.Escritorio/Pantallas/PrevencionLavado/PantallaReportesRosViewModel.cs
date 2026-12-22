using System.Collections.ObjectModel;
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

/// <summary>Formulario modal para registrar la constancia manual de envío de un ROS.</summary>
public sealed record FormularioConstanciaEnvioRos(PantallaReportesRosViewModel Pantalla);

/// <summary>Generación local del expediente ROS y registro de constancia manual ante la UAFE.</summary>
public sealed partial class PantallaReportesRosViewModel : PantallaOperativaViewModel, IPantalla
{
    /// <inheritdoc />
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
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.GenerarRosYRegistrarSuEnvioManual];


    private ServicioPrevencionDeLavado.ServicioPrevencionDeLavadoClient Cliente =>
        Canal.Cliente<ServicioPrevencionDeLavado.ServicioPrevencionDeLavadoClient>();

    public IReadOnlyList<string> FiltrosEnvio { get; } = [string.Empty, "PENDIENTE", "ENVIADO"];

    public TablaTextoViewModel TablaRos { get; } = new("REFERENCIA", "CONOCIMIENTO", "ENVÍO", "NÚMERO UAFE", "ESTADO");
    public ObservableCollection<OpcionSesionOrganoCatalogo> SesionesDisponibles { get; } = [];

    [ObservableProperty] public partial OpcionSesionOrganoCatalogo? SesionComiteSeleccionada { get; set; }
    [ObservableProperty] public partial OpcionSesionOrganoCatalogo? EnvioSesionComiteSeleccionada { get; set; }

    [ObservableProperty] public partial string FiltroEnvio { get; set; } = string.Empty;
    [ObservableProperty] public partial string TotalRosConsulta { get; private set; } = "—";
    [ObservableProperty] public partial string RosPendientesConsulta { get; private set; } = "—";
    [ObservableProperty] public partial string RosEnviadosConsulta { get; private set; } = "—";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenAlertaLavado))]
    public partial string AlertaLavadoId { get; set; } = string.Empty;

    [ObservableProperty] public partial string FechaConocimiento { get; set; } = string.Empty;
    [ObservableProperty] public partial string SesionComiteId { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenReporteEmitido))]
    public partial string ReporteEmitidoId { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenContraparte))]
    public partial string ContraparteId { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenSenal))]
    public partial string SenalId { get; set; } = string.Empty;

    [ObservableProperty] public partial string MontoManualTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string MotivoManual { get; set; } = string.Empty;
    [ObservableProperty] public partial string AnalisisManual { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenRosSeleccionado))]
    public partial string RosId { get; set; } = string.Empty;

    [ObservableProperty] public partial string FechaEnvio { get; set; } = string.Empty;
    [ObservableProperty] public partial string NumeroUafe { get; set; } = string.Empty;
    [ObservableProperty] public partial string EnvioSesionComiteId { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TieneArchivoLocal))]
    public partial string ResumenRos { get; private set; } = string.Empty;

    /// <summary>Indica si existe un expediente ROS generado disponible para guardar en disco.</summary>
    public bool TieneArchivoLocal => _contenidoExpediente.Length > 0;

    public string ResumenRosSeleccionado => FormatearResumenOpcional(
        RosId,
        "Sin ROS seleccionado.",
        "ROS seleccionado");

    public string ResumenAlertaLavado => FormatearResumenOpcional(
        AlertaLavadoId,
        "Sin alerta de lavado vinculada.",
        "Alerta de lavado");

    public string ResumenReporteEmitido => FormatearResumenOpcional(
        ReporteEmitidoId,
        "Sin reporte emitido vinculado.",
        "Reporte emitido");

    public string ResumenContraparte => FormatearResumenOpcional(
        ContraparteId,
        "Sin contraparte vinculada.",
        "Contraparte vinculada");

    public string ResumenSenal => FormatearResumenOpcional(
        SenalId,
        "Sin señal de alerta vinculada.",
        "Señal de alerta");

    private static string FormatearResumenOpcional(string valor, string vacio, string etiqueta) =>
        string.IsNullOrWhiteSpace(valor) ? vacio : $"{etiqueta} (referencia {FormatosOperativos.FormatearReferencia(valor, FormatosOperativos.EstiloReferencia.CompactaConElipsis)}).";

    partial void OnSesionComiteSeleccionadaChanged(OpcionSesionOrganoCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.SesionId) || string.IsNullOrWhiteSpace(SesionComiteId)))
        {
            SesionComiteId = value.SesionId;
        }
    }

    partial void OnEnvioSesionComiteSeleccionadaChanged(OpcionSesionOrganoCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.SesionId) || string.IsNullOrWhiteSpace(EnvioSesionComiteId)))
        {
            EnvioSesionComiteId = value.SesionId;
        }
    }

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        if (UsuarioActualId is null)
        {
            return;
        }

        var sesionesTask = ConsultasRapidasCanal.ListarSesionesYResolucionesAsync(Canal, Plazo(), ct);
        var consultaTask = ConsultarRosCommand.CanExecute(null) ? ConsultarRosCommand.ExecuteAsync(null) : Task.CompletedTask;
        await Task.WhenAll(sesionesTask, consultaTask);

        if (ct.IsCancellationRequested)
        {
            return;
        }

        var (sesiones, _, aviso) = await sesionesTask;
        SesionesDisponibles.Clear();
        SesionesDisponibles.Add(new OpcionSesionOrganoCatalogo(string.Empty, "Sin sesión de comité seleccionada"));
        foreach (var sesion in sesiones)
        {
            SesionesDisponibles.Add(sesion);
        }

        SesionComiteSeleccionada = SeleccionarSesion(SesionComiteId);
        EnvioSesionComiteSeleccionada = SeleccionarSesion(EnvioSesionComiteId);

        if (!string.IsNullOrWhiteSpace(aviso))
        {
            PublicarAviso(TipoNotificacion.Advertencia, aviso);
        }
    }

    private OpcionSesionOrganoCatalogo? SeleccionarSesion(string sesionId) =>
        string.IsNullOrWhiteSpace(sesionId)
            ? SesionesDisponibles.FirstOrDefault()
            : SesionesDisponibles.FirstOrDefault(x => string.Equals(x.SesionId, sesionId, StringComparison.OrdinalIgnoreCase));

    [RelayCommand]
    private void AbrirGenerarRos()
    {
        if (PuedeEscribir)
        {
            AbrirDrawerFlotante(new FormularioGenerarRos(this));
        }
    }

    [RelayCommand]
    private void AbrirConstanciaEnvioRos(FilaTexto? fila)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (fila?.Id is { Length: > 0 } id)
        {
            TablaRos.Seleccionada = fila;
            RosId = id;
            Canal.Operativo.UltimoRosId = id;
        }

        if (string.IsNullOrWhiteSpace(RosId))
        {
            AvisarError("Seleccione un reporte ROS de la tabla para registrar su constancia.");
            return;
        }

        AbrirModalFlotante(new FormularioConstanciaEnvioRos(this), 620);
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
                TotalRosConsulta = r.Reportes.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
                RosPendientesConsulta = r.Reportes.Count(x => !x.Enviado).ToString(System.Globalization.CultureInfo.InvariantCulture);
                RosEnviadosConsulta = r.Reportes.Count(x => x.Enviado).ToString(System.Globalization.CultureInfo.InvariantCulture);
                TablaRos.Cargar(r.Reportes.Select(x => new FilaTexto(
                    $"ROS {FormatosOperativos.FormatearReferencia(x.RosId, FormatosOperativos.EstiloReferencia.CompactaConElipsis)}",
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
            LimpiarConsultaRos,
            limpiarAnteCualquierFallo: true);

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
                _nombreSugerido = string.IsNullOrWhiteSpace(r.NombreArchivoSugerido) ? $"ros-{FormatosOperativos.FormatearReferencia(r.RosId, FormatosOperativos.EstiloReferencia.CompactaConElipsis).TrimEnd('…')}.txt" : r.NombreArchivoSugerido;
                _contenidoExpediente = r.ContenidoExpediente ?? string.Empty;
                ResumenRos = $"Expediente ROS de referencia {FormatosOperativos.FormatearReferencia(r.RosId, FormatosOperativos.EstiloReferencia.CompactaConElipsis)} generado · Límite de envío {FechaVisible.Formatear(r.FechaLimiteEnvio)} ({r.PlazoRosDiasTermino} días término) · SHA-256 {r.Sha256Archivo}.";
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

        if (!IdentificadoresPrevencion.TryParse(RosId, out var ros)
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
            $"Se registrará la constancia manual de envío del ROS de referencia {FormatosOperativos.FormatearReferencia(solicitud.RosId, FormatosOperativos.EstiloReferencia.CompactaConElipsis)} con fecha {FechaVisible.Formatear(fechaEnvio)} y comprobante UAFE {solicitud.NumeroUafe}. Esta acción no transmite datos a la UAFE.",
            "Registrar envío",
            ct =>
            {
                if (!IdentificadoresPrevencion.Iguales(solicitud.RosId, RosId) || solicitud.NumeroUafe != NumeroUafe.Trim()
                    || !FormatosOperativos.TryParseFechaIso(FechaEnvio, out var fechaActual) || fechaActual != solicitud.FechaEnvio
                    || !FormatosOperativos.TryParseUuidOpcional(EnvioSesionComiteId, out var sesionActual) || sesionActual != solicitud.SesionComiteId
               )
                {
                    AvisarError("Los datos cambiaron. Revise la operación y confirme nuevamente.");
                    return Task.CompletedTask;
                }

                return EscribirAsync(
                    "D11.RegistrarEnvioRos",
                    (id, token) =>
                    {
                        solicitud.ComandoId = id;
                        return Cliente.RegistrarEnvioRosAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                    },
                    static r => r.Exito ? null : ErrorPorDefecto(r.Error, "No se pudo registrar el envío del ROS."),
                    r =>
                    {
                        ResumenRos = $"ROS de referencia {FormatosOperativos.FormatearReferencia(r.RosId, FormatosOperativos.EstiloReferencia.CompactaConElipsis)} · Constancia manual registrada el {FechaVisible.Formatear(r.FechaEnvio)} · N.º UAFE {r.NumeroUafe} · En plazo: {(r.DentroDePlazo ? "Sí" : "No")}.";
                        CerrarFormularioFlotanteAlExito();
                        AvisarExito("Constancia manual de envío ROS registrada.");
                    },
                    ct);
            });
    }

    [RelayCommand]
    private async Task GuardarExpedienteAsync(CancellationToken ct)
    {
        if (_contenidoExpediente.Length == 0)
        {
            return;
        }

        try
        {
            await GuardarArchivoAsync(_nombreSugerido, Encoding.UTF8.GetBytes(_contenidoExpediente), ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // La vista o la selección que abrió el selector ya no está activa.
        }
    }

    partial void OnFiltroEnvioChanged(string value)
    {
        CancelarConsultaActiva(ConsultarRosCommand);
        LimpiarConsultaRos();
    }

    private void LimpiarConsultaRos()
    {
        TablaRos.Limpiar();
        TotalRosConsulta = RosPendientesConsulta = RosEnviadosConsulta = "—";
    }

    partial void OnRosIdChanged(string value)
    {
        GuardarExpedienteCommand.Cancel();
        _contenidoExpediente = string.Empty;
        ResumenRos = string.Empty;
    }

    internal void AlDesmontarVista() =>
        CancelarConsultaActiva(ConsultarRosCommand, GuardarExpedienteCommand);

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        CancelarConsultaActiva(ConsultarRosCommand, GuardarExpedienteCommand);
    }

    protected override void AlLiberar()
    {
        CancelarConsultaActiva(ConsultarRosCommand, GuardarExpedienteCommand);
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        FiltroEnvio = AlertaLavadoId = FechaConocimiento = SesionComiteId = ReporteEmitidoId =
            ContraparteId = SenalId = MontoManualTexto = MotivoManual = AnalisisManual =
            RosId = FechaEnvio = NumeroUafe = EnvioSesionComiteId = string.Empty;
        TotalRosConsulta = RosPendientesConsulta = RosEnviadosConsulta = "—";
        _contenidoExpediente = string.Empty;
        _nombreSugerido = "ros.txt";
        ResumenRos = string.Empty;
        SesionComiteSeleccionada = SesionesDisponibles.FirstOrDefault();
        EnvioSesionComiteSeleccionada = SesionesDisponibles.FirstOrDefault();
        TablaRos.Limpiar();
    }
}
