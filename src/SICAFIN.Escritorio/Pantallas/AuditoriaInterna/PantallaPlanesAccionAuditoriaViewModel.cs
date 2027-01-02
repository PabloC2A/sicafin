using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.AuditoriaInterna;
using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Formulario modal para comprometer un plan de acción sobre un hallazgo.</summary>
public sealed record FormularioComprometerPlan(PantallaPlanesAccionAuditoriaViewModel Pantalla);

/// <summary>Formulario modal para registrar seguimiento de un plan de acción.</summary>
public sealed record FormularioSeguimientoPlan(PantallaPlanesAccionAuditoriaViewModel Pantalla);

/// <summary>Compromiso y seguimiento de planes de acción sobre hallazgos de auditoría.</summary>
public sealed partial class PantallaPlanesAccionAuditoriaViewModel(CanalServicio canal)
    : PantallaOperativaViewModel(canal), IPantalla
{
    private string? _planConsultado;
    private string? _hallazgoFormulario;
    private string? _planFormulario;
    [ObservableProperty] public partial int TotalSeguimientos { get; private set; }
    [ObservableProperty] public partial int TotalEvidencias { get; private set; }

    /// <inheritdoc />
    public string Titulo => "Planes de acción y seguimiento";

    /// <inheritdoc />
    public string Modulo => "Auditoría interna";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.SeguirPlanDeAccion];


    private ListadoAuditoriaViewModel? _listado;
    public ListadoAuditoriaViewModel Listado => _listado ??= new(
        [new(string.Empty, "Todos"), new("PENDIENTE", "Pendiente"), new("EN_CURSO", "En curso"), new("CUMPLIDO", "Cumplido")],
        (busqueda, filtro, pagina, tamanoPagina, ct) => Cliente.ListarPlanesAccionAsync(
            new ListarPlanesAccionSolicitud { Busqueda = busqueda, Filtro = filtro, Pagina = pagina, TamanoPagina = tamanoPagina },
            deadline: Plazo(), cancellationToken: ct),
        async id =>
        {
            ConsultaPlanId = id;
            await ConsultarPlanCommand.ExecuteAsync(null);
        },
        () => ConsultaPlanId = string.Empty,
        () => VersionSesion, EsSesionVigente, () => UsuarioActualId is not null, () => Canal.SesionBloqueada, NotificarErrorSesion);

    private ServicioAuditoriaInterna.ServicioAuditoriaInternaClient Cliente =>
        Canal.Cliente<ServicioAuditoriaInterna.ServicioAuditoriaInternaClient>();

    public TablaTextoViewModel TablaSeguimientos { get; } = new("REFERENCIA", "FECHA", "AVANCE", "VERIFICADO POR", string.Empty);

    [ObservableProperty] public partial string ConsultaPlanId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenPlan { get; private set; } = string.Empty;

    [NotifyPropertyChangedFor(nameof(ResumenHallazgo))]
    [ObservableProperty] public partial string HallazgoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string AccionComprometida { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResponsableId { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaCompromiso { get; set; } = string.Empty;

    [NotifyPropertyChangedFor(nameof(ResumenSeguimientoPlan))]
    [ObservableProperty] public partial string SeguimientoPlanId { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaSeguimiento { get; set; } = string.Empty;
    [ObservableProperty] public partial string Avance { get; set; } = string.Empty;
    [ObservableProperty] public partial string EvidenciaArchivoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenSeguimiento { get; private set; } = string.Empty;

    [RelayCommand]
    private void AbrirComprometerPlan()
    {
        if (PuedeEscribir)
        {
            _hallazgoFormulario = HallazgoId;
            AbrirModalFlotante(new FormularioComprometerPlan(this));
        }
    }

    [RelayCommand]
    private void AbrirRegistrarSeguimiento()
    {
        if (PuedeEscribir)
        {
            _planFormulario = SeguimientoPlanId;
            AbrirModalFlotante(new FormularioSeguimientoPlan(this));
        }
    }

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        var op = Canal.Operativo;
        HallazgoId = op.UltimoHallazgoAuditoriaId ?? string.Empty;
        ConsultaPlanId = SeguimientoPlanId = op.UltimoPlanAccionAuditoriaId ?? string.Empty;
    }

    [RelayCommand]
    private Task ConsultarPlanAsync(CancellationToken ct)
    {
        if (!FormatosOperativos.TryParseUuid(ConsultaPlanId, out var plan))
        {
            AvisarError("Ingrese el identificador del plan de acción.");
            return Task.CompletedTask;
        }

        return LeerAsync(
            token => Cliente.ConsultarPlanAccionAsync(
                new ConsultarPlanAccionSolicitud { PlanAccionId = plan.ToString("D") },
                deadline: Plazo(),
                cancellationToken: token),
            static r => r.Exito && r.Plan is not null,
            static r => r.Error,
            r =>
            {
                var p = r.Plan;
                _planConsultado = p.PlanAccionId;
                TotalSeguimientos = p.Seguimientos.Count;
                TotalEvidencias = p.Evidencias.Count;
                Canal.Operativo.UltimoPlanAccionAuditoriaId = p.PlanAccionId;
                SeguimientoPlanId = p.PlanAccionId;
                TablaSeguimientos.Cargar(p.Seguimientos.Select(s => new FilaTexto(
                    ReferenciaAuditoria.Corta(s.SeguimientoId),
                    FechaVisible.Formatear(s.Fecha),
                    s.Avance,
                    s.VerificadoPor,
                    string.Empty,
                    s.SeguimientoId)));
                ResumenPlan = $"Plan {ReferenciaAuditoria.Corta(p.PlanAccionId)} · {ReferenciaAuditoria.Etiqueta(p.Estado)} · Compromiso {FechaVisible.Formatear(p.FechaCompromiso)} · Acción: {p.Accion} · Evidencias: {p.Evidencias.Count}.";
                AvisarExito("Plan de acción consultado.");
            },
            "No se pudo consultar el plan de acción.",
            ct,
            LimpiarConsulta);
    }

    [RelayCommand]
    private async Task ComprometerPlanAsync(CancellationToken ct)
    {
        if (!PuedeEscribir)
        {
            return;
        }

        if (MostrarFormularioFlotante && _hallazgoFormulario != HallazgoId)
        {
            AvisarError("El hallazgo seleccionado cambió. Cierre el formulario y vuelva a abrirlo.");
            return;
        }

        if (!FormatosOperativos.TryParseUuid(HallazgoId, out var hallazgo)
            || string.IsNullOrWhiteSpace(AccionComprometida)
            || !FormatosOperativos.TryParseUuid(ResponsableId, out var responsable)
            || !FormatosOperativos.TryParseFechaIso(FechaCompromiso, out var compromiso))
        {
            AvisarError("Verifique identificador de hallazgo, acción comprometida, identificador del responsable y fecha compromiso (DD/MM/AAAA).");
            return;
        }

        var solicitud = new ComprometerPlanAccionSolicitud
        {
            HallazgoId = hallazgo.ToString("D"),
            Accion = AccionComprometida.Trim(),
            ResponsableId = responsable.ToString("D"),
            FechaCompromiso = compromiso,
        };

        await EscribirAsync(
            "D14.ComprometerPlanAccion",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.ComprometerPlanAccionAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito && r.Plan is not null ? null : ErrorPorDefecto(r.Error, "No se pudo comprometer el plan de acción."),
            r =>
            {
                Canal.Operativo.UltimoPlanAccionAuditoriaId = r.Plan.PlanAccionId;
                ConsultaPlanId = SeguimientoPlanId = r.Plan.PlanAccionId;
                ResumenPlan = $"Plan {ReferenciaAuditoria.Corta(r.Plan.PlanAccionId)} · {ReferenciaAuditoria.Etiqueta(r.Plan.Estado)} · Compromiso {FechaVisible.Formatear(r.Plan.FechaCompromiso)}.";
                CerrarFormularioFlotanteAlExito();
                AvisarExito("Plan de acción comprometido.");
            },
            ct);
    }

    [RelayCommand]
    private async Task RegistrarSeguimientoAsync(CancellationToken ct)
    {
        if (!PuedeEscribir)
        {
            return;
        }

        if (MostrarFormularioFlotante && _planFormulario != SeguimientoPlanId)
        {
            AvisarError("El plan seleccionado cambió. Cierre el formulario y vuelva a abrirlo.");
            return;
        }

        if (!FormatosOperativos.TryParseUuid(SeguimientoPlanId, out var plan)
            || !FormatosOperativos.TryParseFechaIso(FechaSeguimiento, out var fecha)
            || string.IsNullOrWhiteSpace(Avance)
            || !FormatosOperativos.TryParseUuidOpcional(EvidenciaArchivoId, out var evidencia))
        {
            AvisarError("Verifique identificador del plan, fecha (DD/MM/AAAA), avance y evidencia opcional.");
            return;
        }

        var solicitud = new RegistrarSeguimientoPlanAccionSolicitud
        {
            PlanAccionId = plan.ToString("D"),
            Fecha = fecha,
            Avance = Avance.Trim(),
            EvidenciaArchivoId = evidencia,
        };

        await EscribirAsync(
            "D14.RegistrarSeguimientoPlanAccion",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.RegistrarSeguimientoPlanAccionAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito && r.Seguimiento is not null ? null : ErrorPorDefecto(r.Error, "No se pudo registrar el seguimiento."),
            r =>
            {
                Canal.Operativo.UltimoPlanAccionAuditoriaId = r.Seguimiento.PlanAccionId;
                ResumenSeguimiento = $"Seguimiento registrado · Estado del plan: {ReferenciaAuditoria.Etiqueta(r.Seguimiento.EstadoPlan)}.";
                CerrarFormularioFlotanteAlExito();
                AvisarExito("Seguimiento registrado.");
            },
            ct);
    }

    partial void OnConsultaPlanIdChanged(string value)
    {
        if (FormatosOperativos.TryParseUuid(value, out var actual)
            && FormatosOperativos.TryParseUuid(_planConsultado, out var consultado) && actual == consultado)
        {
            return;
        }
        CancelarConsultaActiva(ConsultarPlanCommand);
        LimpiarConsulta();
    }

    private void LimpiarConsulta()
    {
        if (_planConsultado is not null && SeguimientoPlanId == _planConsultado)
        {
            SeguimientoPlanId = string.Empty;
        }
        _planConsultado = null;
        TotalSeguimientos = TotalEvidencias = 0;
        TablaSeguimientos.Limpiar();
        ResumenPlan = string.Empty;
    }

    protected override void AlCambiarUsuario()
    {
        _listado?.Limpiar();
        ResponsablesDisponibles = [];
        MostrarCapturaResponsable = false;
        base.AlCambiarUsuario();
        CancelarConsultaActiva(ConsultarPlanCommand);
    }

    protected override void AlLiberar()
    {
        _listado?.Limpiar();
        AlDesmontarVista();
        base.AlLiberar();
    }

    internal void AlDesmontarVista()
    {
        CancelarConsultaActiva(ConsultarPlanCommand);
        if (!Ocupado)
        {
            _hallazgoFormulario = _planFormulario = null;
            CerrarFormularioFlotanteAlExito();
        }
    }

    protected override void LimpiarFormulario()
    {
        ResponsableSeleccionado = null;
        ConsultaPlanId = HallazgoId = AccionComprometida = ResponsableId = FechaCompromiso =
            SeguimientoPlanId = FechaSeguimiento = Avance = EvidenciaArchivoId = ResumenSeguimiento = string.Empty;
        LimpiarConsulta();
    }

    /// <summary>Opciones disponibles para el formulario.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<OpcionUsuarioCatalogo> ResponsablesDisponibles { get; private set; } = [];

    /// <summary>Opción elegida en el formulario.</summary>
    [ObservableProperty]
    public partial OpcionUsuarioCatalogo? ResponsableSeleccionado { get; set; }

    partial void OnResponsableSeleccionadoChanged(OpcionUsuarioCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.UsuarioId) || string.IsNullOrWhiteSpace(ResponsableId)))
        {
            ResponsableId = value.UsuarioId;
        }
    }


    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        var version = VersionSesion;
        var (usuarios, aviso) = await ConsultasRapidasCanal.ListarUsuariosActivosAsync(Canal, Plazo(), ct);
        if (ct.IsCancellationRequested || !EsSesionVigente(version))
        {
            return;
        }

        MostrarCapturaResponsable = !string.IsNullOrWhiteSpace(aviso);
        ResponsablesDisponibles = usuarios;
        ResponsableSeleccionado = ResponsablesDisponibles.FirstOrDefault(opcion => opcion.UsuarioId == ResponsableId);
        if (!string.IsNullOrWhiteSpace(aviso))
        {
            PublicarAviso(TipoNotificacion.Advertencia, aviso);
        }
    }


    /// <summary>Resumen de la referencia usada en la operación.</summary>
    public string ResumenHallazgo => string.IsNullOrWhiteSpace(HallazgoId)
        ? "Cargue el último hallazgo de la sesión."
        : $"Hallazgo seleccionado · {ReferenciaAuditoria.Corta(HallazgoId)}.";


    /// <summary>Resumen de la referencia usada en la operación.</summary>
    public string ResumenSeguimientoPlan => string.IsNullOrWhiteSpace(SeguimientoPlanId)
        ? "Consulte un plan o cargue el último de la sesión."
        : $"Plan seleccionado · {ReferenciaAuditoria.Corta(SeguimientoPlanId)}.";


    /// <summary>El registro puede usar la referencia manual cuando el rol no puede listar usuarios.</summary>
    [ObservableProperty]
    public partial bool MostrarCapturaResponsable { get; private set; }

}
