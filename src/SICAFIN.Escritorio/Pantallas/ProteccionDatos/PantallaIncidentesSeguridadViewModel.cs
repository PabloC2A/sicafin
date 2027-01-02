using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Acción de gestión aplicable sobre un incidente de seguridad seleccionado.</summary>
public enum AccionIncidenteSeguridad
{
    Contencion,
    RiesgoImprobable,
    Notificacion,
    Cierre,
}

/// <summary>Formulario lateral para registrar un incidente de seguridad LOPDP.</summary>
public sealed record FormularioRegistrarIncidente(PantallaIncidentesSeguridadViewModel Pantalla);

/// <summary>Formulario modal contextual para gestionar un incidente de seguridad.</summary>
public sealed record FormularioGestionIncidenteSeguridad(
    PantallaIncidentesSeguridadViewModel Pantalla,
    AccionIncidenteSeguridad Accion)
{
    /// <summary>Indica si la gestión corresponde a medidas de contención.</summary>
    public bool EsContencion => Accion == AccionIncidenteSeguridad.Contencion;

    /// <summary>Indica si la gestión corresponde a la excepción de riesgo improbable.</summary>
    public bool EsRiesgoImprobable => Accion == AccionIncidenteSeguridad.RiesgoImprobable;

    /// <summary>Indica si la gestión corresponde a la constancia manual de notificación.</summary>
    public bool EsNotificacion => Accion == AccionIncidenteSeguridad.Notificacion;

    /// <summary>Indica si la gestión corresponde al cierre definitivo del incidente.</summary>
    public bool EsCierre => Accion == AccionIncidenteSeguridad.Cierre;

    /// <summary>Título del modal según la acción seleccionada.</summary>
    public string Titulo => Accion switch
    {
        AccionIncidenteSeguridad.Contencion => "Actualizar contención",
        AccionIncidenteSeguridad.RiesgoImprobable => "Excepción de riesgo improbable",
        AccionIncidenteSeguridad.Notificacion => "Constancia de notificación manual",
        AccionIncidenteSeguridad.Cierre => "Cerrar incidente de seguridad",
        _ => "Gestionar incidente",
    };

    /// <summary>Subtítulo contextual del modal según la acción seleccionada.</summary>
    public string Subtitulo => Accion switch
    {
        AccionIncidenteSeguridad.Contencion => "Documente medidas de contención, fecha de conocimiento y evidencias.",
        AccionIncidenteSeguridad.RiesgoImprobable => "Registre la justificación técnica de riesgo improbable para el incidente.",
        AccionIncidenteSeguridad.Notificacion => "Registre la constancia después de notificar por el canal correspondiente. Esta acción no transmite el aviso.",
        AccionIncidenteSeguridad.Cierre => "Documente las medidas correctivas definitivas y evidencias antes del cierre.",
        _ => string.Empty,
    };

    /// <summary>Etiqueta del botón de confirmación del modal.</summary>
    public string TextoAceptar => Accion switch
    {
        AccionIncidenteSeguridad.Contencion => "Actualizar contención",
        AccionIncidenteSeguridad.RiesgoImprobable => "Marcar riesgo improbable",
        AccionIncidenteSeguridad.Notificacion => "Documentar notificación",
        AccionIncidenteSeguridad.Cierre => "Cerrar incidente",
        _ => "Confirmar",
    };

    /// <summary>Estilo semántico del botón de confirmación del modal.</summary>
    public string TipoAceptar => Accion == AccionIncidenteSeguridad.Cierre ? "peligro" : "primario";

    /// <summary>Comando correspondiente a la acción seleccionada.</summary>
    public ICommand ComandoAceptar => Accion switch
    {
        AccionIncidenteSeguridad.Contencion => Pantalla.RegistrarContencionCommand,
        AccionIncidenteSeguridad.RiesgoImprobable => Pantalla.MarcarRiesgoImprobableCommand,
        AccionIncidenteSeguridad.Notificacion => Pantalla.NotificarIncidenteCommand,
        AccionIncidenteSeguridad.Cierre => Pantalla.SolicitarCierreCommand,
        _ => Pantalla.RegistrarContencionCommand,
    };
}

/// <summary>Gestión de incidentes de seguridad y vulneraciones de datos personales.</summary>
public sealed partial class PantallaIncidentesSeguridadViewModel : PantallaOperativaViewModel, IPantalla
{
    /// <inheritdoc />
    public PantallaIncidentesSeguridadViewModel(CanalServicio canal) : base(canal)
    {
        TablaIncidentes.FilaSeleccionada += fila =>
        {
            if (fila.Id is { Length: > 0 } id)
            {
                IncidenteId = id;
                Canal.Operativo.UltimoIncidenteSeguridadId = id;
            }
        };
    }

    /// <inheritdoc />
    public string Titulo => "Incidentes de seguridad";

    /// <inheritdoc />
    public string Modulo => "Privacidad y seguridad";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.GestionarIncidenteDeSeguridad];


    private ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient Cliente =>
        Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>();

    public IReadOnlyList<string> FiltrosDatosPersonales { get; } = ["Todos", "Solo datos personales", "Otros incidentes"];

    public IReadOnlyList<OpcionContrato> TiposIncidente { get; } =
    [
        OpcionContrato.De(TipoIncidenteSeguridadContrato.TipoIncidenteSeguridadAccesoIndebido, "Acceso indebido"),
        OpcionContrato.De(TipoIncidenteSeguridadContrato.TipoIncidenteSeguridadFuga, "Fuga de información"),
        OpcionContrato.De(TipoIncidenteSeguridadContrato.TipoIncidenteSeguridadAlteracion, "Alteración"),
        OpcionContrato.De(TipoIncidenteSeguridadContrato.TipoIncidenteSeguridadPerdida, "Pérdida"),
    ];

    public IReadOnlyList<OpcionContrato> Destinatarios { get; } =
    [
        OpcionContrato.De(DestinatarioIncidenteContrato.DestinatarioIncidenteAutoridad, "Autoridad de protección de datos"),
        OpcionContrato.De(DestinatarioIncidenteContrato.DestinatarioIncidenteSeps, "SEPS"),
        OpcionContrato.De(DestinatarioIncidenteContrato.DestinatarioIncidenteCsirt, "CSIRT"),
        OpcionContrato.De(DestinatarioIncidenteContrato.DestinatarioIncidenteTitulares, "Titulares afectados"),
        OpcionContrato.De(DestinatarioIncidenteContrato.DestinatarioIncidenteEncargado, "Aviso desde encargado"),
    ];

    public TablaTextoViewModel TablaIncidentes { get; } = new("Referencia", "Tipo", "Detección", "Datos personales", "Titulares");

    [ObservableProperty] public partial int TotalIncidentes { get; private set; }
    [ObservableProperty] public partial int TotalDatosPersonales { get; private set; }
    [ObservableProperty] public partial long TotalTitulares { get; private set; }

    private long _versionSeleccion;

    partial void OnIncidenteIdChanged(string value)
    {
        _versionSeleccion++;
        if (ModeloFormularioFlotante is FormularioGestionIncidenteSeguridad)
        {
            InvalidarSelectorEvidencias();
        }
        ResumenIncidente = string.Empty;
        MedidasContencion = FechaConocimientoContencionUtc = EvidenciasContencionTexto =
            JustificacionRiesgo = FechaNotificacionUtc = MedidasCorrectivasCierre = EvidenciasCierreTexto = string.Empty;
        Destinatario = null;
    }

    [ObservableProperty] public partial string FiltroTipoDatos { get; set; } = "Todos";

    // Registro inicial
    [ObservableProperty] public partial string DetectadoUtc { get; set; } = string.Empty;
    [ObservableProperty] public partial string ConocimientoUtc { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionContrato? TipoIncidente { get; set; }
    [ObservableProperty] public partial bool AfectaDatosPersonales { get; set; } = true;
    [ObservableProperty] public partial string TitularesAfectadosTexto { get; set; } = "0";
    [ObservableProperty] public partial string MedidasIniciales { get; set; } = string.Empty;
    [ObservableProperty] public partial string EvidenciasInicialesTexto { get; set; } = string.Empty;

    // Gestión sobre incidente seleccionado
    [NotifyPropertyChangedFor(nameof(ResumenIncidenteSeleccionado))]
    [ObservableProperty] public partial string IncidenteId { get; set; } = string.Empty;
    [ObservableProperty] public partial string MedidasContencion { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaConocimientoContencionUtc { get; set; } = string.Empty;
    [ObservableProperty] public partial string EvidenciasContencionTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string JustificacionRiesgo { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionContrato? Destinatario { get; set; }
    [ObservableProperty] public partial string FechaNotificacionUtc { get; set; } = string.Empty;
    [ObservableProperty] public partial string MedidasCorrectivasCierre { get; set; } = string.Empty;
    [ObservableProperty] public partial string EvidenciasCierreTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenIncidente { get; private set; } = string.Empty;

    [RelayCommand]
    private void AbrirRegistrarIncidente()
    {
        if (PuedeEscribir)
        {
            EvidenciasInicialesTexto = string.Empty;
            AbrirDrawerFlotante(new FormularioRegistrarIncidente(this));
        }
    }

    [RelayCommand]
    private void AbrirGestionIncidente(AccionIncidenteSeguridad accion)
    {
        if (!PuedeEscribir)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(IncidenteId))
        {
            AvisarError("Seleccione un incidente en la tabla.");
            return;
        }

        EvidenciasContencionTexto = EvidenciasCierreTexto = string.Empty;
        AbrirModalFlotante(new FormularioGestionIncidenteSeguridad(this, accion));
    }

    [RelayCommand]
    private void PrecargarDesdeSesion() =>
        IncidenteId = Canal.Operativo.UltimoIncidenteSeguridadId ?? string.Empty;

    /// <inheritdoc />
    protected override Task CargarInicialAlAbrirAsync(CancellationToken ct) =>
        UsuarioActualId is null ? Task.CompletedTask : ListarIncidentesAsync(ct);

    [RelayCommand]
    private Task ListarIncidentesAsync(CancellationToken ct)
    {
        var solicitud = new ListarIncidentesSeguridadSolicitud();
        if (FiltroTipoDatos == "Solo datos personales")
        {
            solicitud.SoloDatosPersonales = true;
        }
        else if (FiltroTipoDatos == "Otros incidentes")
        {
            solicitud.SoloDatosPersonales = false;
        }

        return LeerAsync(
            token => Cliente.ListarIncidentesSeguridadAsync(solicitud, deadline: Plazo(), cancellationToken: token),
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                _versionSeleccion++;
                TotalIncidentes = r.Incidentes.Count;
                TotalDatosPersonales = r.Incidentes.Count(i => i.AfectaDatosPersonales);
                TotalTitulares = r.Incidentes.Sum(i => i.TitularesAfectados);
                TablaIncidentes.Cargar(r.Incidentes.Select(i => new FilaTexto(
                    FormatosOperativos.FormatearReferencia(i.IncidenteId, FormatosOperativos.EstiloReferencia.PrefijoCompacto),
                    OpcionContrato.EtiquetaDe(TiposIncidente, i.Tipo),
                    FechaVisible.Formatear(i.DetectadoUtc),
                    i.AfectaDatosPersonales ? "Sí" : "No",
                    i.TitularesAfectados.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    i.IncidenteId)));
                if (!string.IsNullOrWhiteSpace(IncidenteId) && !r.Incidentes.Any(i => i.IncidenteId == IncidenteId))
                {
                    IncidenteId = string.Empty;
                }

                AvisarExito($"Se encontraron {r.Incidentes.Count} incidente(s) de seguridad.");
            },
            "No se pudieron listar los incidentes de seguridad.",
            ct,
            LimpiarResultadosIncidentes);
    }

    private void LimpiarResultadosIncidentes()
    {
        TablaIncidentes.Limpiar();
        TotalIncidentes = TotalDatosPersonales = 0;
        TotalTitulares = 0;
    }

    [RelayCommand]
    private async Task RegistrarIncidenteAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (TipoIncidente is not { } tipo
            || !FormatosOperativos.TryParseUtcIso(DetectadoUtc, opcional: false, out var detectado)
            || !FormatosOperativos.TryParseUtcIso(ConocimientoUtc, opcional: true, out var conocimiento)
            || !FormatosOperativos.TryParseEnteroLargo(TitularesAfectadosTexto, 0, 100_000_000, out var titulares)
            || !FormatosOperativos.TryParseUuidLista(EvidenciasInicialesTexto, opcional: true, out var evidencias)
            || string.IsNullOrWhiteSpace(MedidasIniciales))
        {
            AvisarError("Verifique fecha de detección, tipo, titulares afectados, medidas iniciales y código de evidencias.");
            return;
        }

        var solicitud = new RegistrarIncidenteSeguridadSolicitud
        {
            DetectadoUtc = detectado,
            FechaConocimientoUtc = conocimiento,
            Tipo = tipo.Como<TipoIncidenteSeguridadContrato>(),
            AfectaDatosPersonales = AfectaDatosPersonales,
            TitularesAfectados = titulares,
            Medidas = MedidasIniciales.Trim(),
        };
        solicitud.ArchivoEvidenciaIds.AddRange(evidencias);

        await EscribirAsync(
            "D13.RegistrarIncidenteSeguridad",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.RegistrarIncidenteSeguridadAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito && r.Incidente is not null ? null : ErrorPorDefecto(r.Error, "No se pudo registrar el incidente."),
            r =>
            {
                CerrarFormularioFlotanteAlExito();
                ActualizarResumen(r.Incidente, "Incidente registrado.");
            },
            ct);
    }

    [RelayCommand]
    private async Task RegistrarContencionAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(IncidenteId, out var incidente)
            || string.IsNullOrWhiteSpace(MedidasContencion)
            || !FormatosOperativos.TryParseUtcIso(FechaConocimientoContencionUtc, opcional: true, out var conocimiento)
            || !FormatosOperativos.TryParseUuidLista(EvidenciasContencionTexto, opcional: true, out var evidencias))
        {
            AvisarError("Verifique identificador de incidente, medidas de contención y evidencias opcionales.");
            return;
        }

        var solicitud = new RegistrarContencionIncidenteSolicitud
        {
            IncidenteId = incidente.ToString("D"),
            Medidas = MedidasContencion.Trim(),
            FechaConocimientoUtc = conocimiento,
        };
        solicitud.ArchivoEvidenciaIds.AddRange(evidencias);

        var version = _versionSeleccion;
        await EscribirAsync(
            "D13.RegistrarContencionIncidente",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.RegistrarContencionIncidenteAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito && r.Incidente is not null ? null : ErrorPorDefecto(r.Error, "No se pudo registrar la contención."),
            r =>
            {
                if (_versionSeleccion == version)
                {
                    CerrarFormularioFlotanteAlExito();
                    ActualizarResumen(r.Incidente, "Contención actualizada.");
                }
            },
            ct);
    }

    [RelayCommand]
    private async Task MarcarRiesgoImprobableAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(IncidenteId, out var incidente)
            || string.IsNullOrWhiteSpace(JustificacionRiesgo))
        {
            AvisarError("Ingrese identificador de incidente y la justificación de riesgo improbable.");
            return;
        }

        var solicitud = new MarcarRiesgoImprobableIncidenteSolicitud
        {
            IncidenteId = incidente.ToString("D"),
            JustificacionRiesgo = JustificacionRiesgo.Trim(),
        };

        var version = _versionSeleccion;
        await EscribirAsync(
            "D13.MarcarRiesgoImprobableIncidente",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.MarcarRiesgoImprobableIncidenteAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito && r.Incidente is not null ? null : ErrorPorDefecto(r.Error, "No se pudo marcar riesgo improbable."),
            r =>
            {
                if (_versionSeleccion == version)
                {
                    CerrarFormularioFlotanteAlExito();
                    ActualizarResumen(r.Incidente, "Excepción de riesgo improbable registrada.");
                }
            },
            ct);
    }

    [RelayCommand]
    private async Task NotificarIncidenteAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (Destinatario is not { } destinatario
            || !FormatosOperativos.TryParseUuid(IncidenteId, out var incidente)
            || !FormatosOperativos.TryParseUtcIso(FechaNotificacionUtc, opcional: false, out var fecha))
        {
            AvisarError("Verifique código de incidente, destinatario y fecha y hora de notificación.");
            return;
        }

        var solicitud = new NotificarIncidenteSeguridadSolicitud
        {
            IncidenteId = incidente.ToString("D"),
            Destinatario = destinatario.Como<DestinatarioIncidenteContrato>(),
            FechaNotificacionUtc = fecha,
        };

        var version = _versionSeleccion;
        await EscribirAsync(
            "D13.NotificarIncidenteSeguridad",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.NotificarIncidenteSeguridadAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito && r.Incidente is not null ? null : ErrorPorDefecto(r.Error, "No se pudo documentar la notificación."),
            r =>
            {
                if (_versionSeleccion == version)
                {
                    CerrarFormularioFlotanteAlExito();
                    ActualizarResumen(r.Incidente, "Constancia manual de notificación registrada.");
                }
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

        if (!FormatosOperativos.TryParseUuid(IncidenteId, out var incidente)
            || string.IsNullOrWhiteSpace(MedidasCorrectivasCierre)
            || !FormatosOperativos.TryParseUuidLista(EvidenciasCierreTexto, opcional: true, out var evidencias))
        {
            AvisarError("Verifique identificador de incidente, medidas correctivas de cierre y evidencias opcionales.");
            return;
        }

        var solicitud = new CerrarIncidenteSeguridadSolicitud
        {
            IncidenteId = incidente.ToString("D"),
            MedidasCorrectivas = MedidasCorrectivasCierre.Trim(),
        };
        solicitud.ArchivoEvidenciaIds.AddRange(evidencias);

        var version = _versionSeleccion;
        var medidas = MedidasCorrectivasCierre;
        var evidencia = EvidenciasCierreTexto;
        Confirmar(
            "Cerrar incidente de seguridad",
            $"Se cerrará el incidente {FormatosOperativos.FormatearReferencia(solicitud.IncidenteId, FormatosOperativos.EstiloReferencia.PrefijoCompacto)} con sus medidas correctivas definitivas.",
            "Cerrar incidente",
            ct => _versionSeleccion != version || !PuedeEscribir ||
                  IncidenteId != solicitud.IncidenteId || MedidasCorrectivasCierre != medidas || EvidenciasCierreTexto != evidencia
                ? Task.CompletedTask : EscribirAsync(
                "D13.CerrarIncidenteSeguridad",
                (id, token) =>
                {
                    solicitud.ComandoId = id;
                    return Cliente.CerrarIncidenteSeguridadAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                },
                static r => r.Exito && r.Incidente is not null ? null : ErrorPorDefecto(r.Error, "No se pudo cerrar el incidente."),
                r =>
                {
                    if (_versionSeleccion == version)
                    {
                        CerrarFormularioFlotanteAlExito();
                        ActualizarResumen(r.Incidente, "Incidente de seguridad cerrado.");
                    }
                },
                ct));
    }

    private void ActualizarResumen(IncidenteSeguridadDatosContrato i, string aviso)
    {
        Canal.Operativo.UltimoIncidenteSeguridadId = i.IncidenteId;
        IncidenteId = i.IncidenteId;
        ResumenIncidente = $"Incidente {FormatosOperativos.FormatearReferencia(i.IncidenteId, FormatosOperativos.EstiloReferencia.PrefijoCompacto)} · Límite autoridad {FechaVisible.Formatear(i.FechaLimiteAutoridades)} (en plazo: {(i.AutoridadEnPlazo ? "Sí" : "No")}) · Límite titulares {FechaVisible.Formatear(i.FechaLimiteTitulares)} · Riesgo improbable: {(i.RiesgoImprobable ? "Sí" : "No")}.";
        AvisarExito(aviso);
    }

    protected override void AlCambiarUsuario()
    {
        InvalidarSelectorEvidencias();
        base.AlCambiarUsuario();
        CancelarConsultaActiva(ListarIncidentesCommand);
    }

    protected override void AlLiberar()
    {
        InvalidarSelectorEvidencias();
        CancelarConsultaActiva(ListarIncidentesCommand);
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        DetectadoUtc = ConocimientoUtc = MedidasIniciales = EvidenciasInicialesTexto = IncidenteId =
            MedidasContencion = FechaConocimientoContencionUtc = EvidenciasContencionTexto = JustificacionRiesgo =
            FechaNotificacionUtc = MedidasCorrectivasCierre = EvidenciasCierreTexto = ResumenIncidente = string.Empty;
        FiltroTipoDatos = "Todos";
        TitularesAfectadosTexto = "0";
        TipoIncidente = Destinatario = null;
        AfectaDatosPersonales = true;
        TablaIncidentes.Limpiar();
        TotalIncidentes = TotalDatosPersonales = 0;
        TotalTitulares = 0;
        _versionSeleccion++;
    }

    /// <summary>Resumen de la referencia usada en la operación.</summary>
    public string ResumenIncidenteSeleccionado => string.IsNullOrWhiteSpace(IncidenteId)
        ? "Seleccione un incidente en la tabla."
        : $"Incidente seleccionado · {FormatosOperativos.FormatearReferencia(IncidenteId, FormatosOperativos.EstiloReferencia.PrefijoCompacto)}.";

}
