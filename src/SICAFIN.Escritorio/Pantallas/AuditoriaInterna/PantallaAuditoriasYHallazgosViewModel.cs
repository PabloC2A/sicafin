using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.AuditoriaInterna;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Planificación, registro de auditor, hallazgos e informe de auditoría interna.</summary>
public sealed partial class PantallaAuditoriasYHallazgosViewModel : PantallaOperativaViewModel, IPantalla
{
    public PantallaAuditoriasYHallazgosViewModel(CanalServicio canal) : base(canal)
    {
        TablaHallazgos.FilaSeleccionada += fila =>
        {
            if (fila.Id is { Length: > 0 } id)
            {
                Canal.Operativo.UltimoHallazgoAuditoriaId = id;
            }
        };
    }

    /// <inheritdoc />
    public string Titulo => "Auditorías y hallazgos";

    /// <inheritdoc />
    public string Modulo => "Auditoría interna";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = ["d14.planificar_y_ejecutar_auditoria"];

    internal override string RolRequerido => "AUDITOR";

    private ServicioAuditoriaInterna.ServicioAuditoriaInternaClient Cliente =>
        Canal.Cliente<ServicioAuditoriaInterna.ServicioAuditoriaInternaClient>();

    public IReadOnlyList<string> TiposAuditor { get; } = ["INTERNO", "EXTERNO"];
    public IReadOnlyList<string> TiposAuditoria { get; } = ["INTERNA", "EXTERNA", "ESPECIAL"];
    public IReadOnlyList<string> NivelesRiesgo { get; } = ["BAJO", "MEDIO", "ALTO", "CRITICO"];

    public TablaTextoViewModel TablaHallazgos { get; } = new("HALLAZGO", "TÍTULO", "RIESGO", "CRITERIO", "EVIDENCIAS");

    // Consulta
    [ObservableProperty] public partial string ConsultaAuditoriaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenAuditoria { get; private set; } = string.Empty;

    // Auditor
    [ObservableProperty] public partial string AuditorId { get; set; } = string.Empty;
    [ObservableProperty] public partial string AuditorPersonaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string AuditorTipo { get; set; } = "INTERNO";
    [ObservableProperty] public partial string RegistroCalificacionSeps { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenAuditor { get; private set; } = string.Empty;

    // Abrir auditoría
    [ObservableProperty] public partial string TipoAuditoria { get; set; } = "INTERNA";
    [ObservableProperty] public partial string PeriodoDesde { get; set; } = string.Empty;
    [ObservableProperty] public partial string PeriodoHasta { get; set; } = string.Empty;
    [ObservableProperty] public partial string PlanControlId { get; set; } = string.Empty;
    [ObservableProperty] public partial string PlanAnioTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string PlanActividades { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResolucionId { get; set; } = string.Empty;
    [ObservableProperty] public partial bool EsVerificacionPla { get; set; }
    [ObservableProperty] public partial string VerificacionPlaAnioTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string VerificacionPlaConclusion { get; set; } = string.Empty;

    // Hallazgo
    [ObservableProperty] public partial string HallazgoAuditoriaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string HallazgoTitulo { get; set; } = string.Empty;
    [ObservableProperty] public partial string HallazgoCondicion { get; set; } = string.Empty;
    [ObservableProperty] public partial string HallazgoCriterio { get; set; } = string.Empty;
    [ObservableProperty] public partial string HallazgoArticuloId { get; set; } = string.Empty;
    [ObservableProperty] public partial string HallazgoRiesgo { get; set; } = "MEDIO";
    [ObservableProperty] public partial string HallazgoRecomendacion { get; set; } = string.Empty;
    [ObservableProperty] public partial string HallazgoEvidenciaArchivoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenHallazgo { get; private set; } = string.Empty;

    // Informe final
    [ObservableProperty] public partial string InformeAuditoriaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string InformePeriodoHasta { get; set; } = string.Empty;
    [ObservableProperty] public partial string InformeOpinion { get; set; } = string.Empty;
    [ObservableProperty] public partial string InformeArchivoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenInforme { get; private set; } = string.Empty;

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        var op = Canal.Operativo;
        AuditorId = op.UltimoAuditorId ?? string.Empty;
        ConsultaAuditoriaId = HallazgoAuditoriaId = InformeAuditoriaId = op.UltimaAuditoriaId ?? string.Empty;
        HallazgoArticuloId = op.UltimoArticuloNormaId ?? string.Empty;
    }

    [RelayCommand]
    private Task ConsultarAuditoriaAsync(CancellationToken ct)
    {
        if (!FormatosOperativos.TryParseUuid(ConsultaAuditoriaId, out var auditoria))
        {
            AvisarError("Ingrese el identificador de la auditoría a consultar.");
            return Task.CompletedTask;
        }

        return LeerAsync(
            token => Cliente.ConsultarAuditoriaAsync(
                new ConsultarAuditoriaSolicitud { AuditoriaId = auditoria.ToString("D") },
                deadline: Plazo(),
                cancellationToken: token),
            static r => r.Exito && r.Auditoria is not null,
            static r => r.Error,
            r =>
            {
                var a = r.Auditoria;
                Canal.Operativo.UltimaAuditoriaId = a.AuditoriaId;
                Canal.Operativo.UltimoAuditorId = a.AuditorId;
                HallazgoAuditoriaId = InformeAuditoriaId = a.AuditoriaId;
                TablaHallazgos.Cargar(a.Hallazgos.Select(h => new FilaTexto(
                    h.HallazgoId,
                    h.Titulo,
                    h.Riesgo,
                    h.Criterio,
                    h.Evidencias.Count.ToString(CultureInfo.InvariantCulture),
                    h.HallazgoId)));
                if (a.Hallazgos.FirstOrDefault() is { } primero)
                {
                    Canal.Operativo.UltimoHallazgoAuditoriaId = primero.HallazgoId;
                }

                ResumenAuditoria = $"Auditoría {a.AuditoriaId} · Tipo {a.TipoAuditoria} · Período {a.PeriodoDesde}..{a.PeriodoHasta} · Opinión {(string.IsNullOrEmpty(a.Opinion) ? "Pendiente" : a.Opinion)}.";
                AvisarExito($"Auditoría consultada con {a.Hallazgos.Count} hallazgo(s).");
            },
            "No se pudo consultar el detalle de la auditoría.",
            ct,
            LimpiarConsulta);
    }

    [RelayCommand]
    private async Task RegistrarAuditorAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(AuditorPersonaId, out var persona)
            || !FormatosOperativos.TryParseUuidOpcional(AuditorId, out var auditorId))
        {
            AvisarError("Verifique identificador de persona y identificador opcional de auditor.");
            return;
        }

        var solicitud = new RegistrarOActualizarAuditorSolicitud
        {
            PersonaId = persona.ToString("D"),
            Tipo = AuditorTipo,
            RegistroCalificacionSeps = RegistroCalificacionSeps.Trim(),
            AuditorId = auditorId,
        };

        await EscribirAsync(
            "D14.RegistrarOActualizarAuditor",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.RegistrarOActualizarAuditorAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito && r.Auditor is not null ? null : ErrorPorDefecto(r.Error, "No se pudo registrar o actualizar el auditor."),
            r =>
            {
                Canal.Operativo.UltimoAuditorId = r.Auditor.AuditorId;
                AuditorId = r.Auditor.AuditorId;
                ResumenAuditor = $"Auditor {r.Auditor.AuditorId} ({r.Auditor.Tipo}) · Calificación SEPS {r.Auditor.RegistroCalificacionSeps} · Actualizado: {(r.Auditor.FueActualizado ? "Sí" : "No")}.";
                AvisarExito("Auditor registrado o actualizado.");
            },
            ct);
    }

    [RelayCommand]
    private async Task AbrirAuditoriaAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuidOpcional(AuditorId, out var auditor)
            || !FormatosOperativos.TryParseUuidOpcional(AuditorPersonaId, out var persona)
            || !FormatosOperativos.TryParseFechaIso(PeriodoDesde, out var desde)
            || !FormatosOperativos.TryParseFechaIso(PeriodoHasta, out var hasta)
            || !FormatosOperativos.TryParseUuidOpcional(PlanControlId, out var plan)
            || !FormatosOperativos.TryParseUuidOpcional(ResolucionId, out var resolucion))
        {
            AvisarError("Verifique fechas del período (DD/MM/AAAA) y identificador opcionales de auditor, plan o resolución.");
            return;
        }

        var solicitud = new AbrirAuditoriaSolicitud
        {
            AuditorId = auditor,
            PersonaAuditorId = persona,
            TipoAuditor = AuditorTipo,
            RegistroCalificacionSeps = RegistroCalificacionSeps.Trim(),
            TipoAuditoria = TipoAuditoria,
            PeriodoDesde = desde,
            PeriodoHasta = hasta,
            PlanControlId = plan,
            PlanActividades = PlanActividades.Trim(),
            ResolucionId = resolucion,
            EsVerificacionIndependientePla = EsVerificacionPla,
            VerificacionPlaConclusion = VerificacionPlaConclusion.Trim(),
        };
        if (!string.IsNullOrWhiteSpace(PlanAnioTexto))
        {
            if (!FormatosOperativos.TryParseEntero(PlanAnioTexto, 2000, 2100, out var planAnio))
            {
                AvisarError("El año del plan de control debe estar entre 2000 y 2100.");
                return;
            }

            solicitud.PlanAnio = planAnio;
        }

        if (!string.IsNullOrWhiteSpace(VerificacionPlaAnioTexto))
        {
            if (!FormatosOperativos.TryParseEntero(VerificacionPlaAnioTexto, 2000, 2100, out var plaAnio))
            {
                AvisarError("El año de verificación PLA debe estar entre 2000 y 2100.");
                return;
            }

            solicitud.VerificacionPlaAnio = plaAnio;
        }

        await EscribirAsync(
            "D14.AbrirAuditoria",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.AbrirAuditoriaAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito && r.Auditoria is not null ? null : ErrorPorDefecto(r.Error, "No se pudo abrir la auditoría."),
            r =>
            {
                var a = r.Auditoria;
                Canal.Operativo.UltimaAuditoriaId = a.AuditoriaId;
                Canal.Operativo.UltimoAuditorId = a.AuditorId;
                ConsultaAuditoriaId = HallazgoAuditoriaId = InformeAuditoriaId = a.AuditoriaId;
                AvisarExito($"Auditoría {a.AuditoriaId} abierta.");
            },
            ct);
    }

    [RelayCommand]
    private async Task RegistrarHallazgoAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(HallazgoAuditoriaId, out var auditoria)
            || string.IsNullOrWhiteSpace(HallazgoTitulo)
            || string.IsNullOrWhiteSpace(HallazgoCondicion)
            || !FormatosOperativos.TryParseUuidOpcional(HallazgoArticuloId, out var articulo)
            || !FormatosOperativos.TryParseUuidOpcional(HallazgoEvidenciaArchivoId, out var evidencia))
        {
            AvisarError("Verifique identificador de auditoría, título, condición y identificador opcionales de artículo/evidencia.");
            return;
        }

        var solicitud = new RegistrarHallazgoSolicitud
        {
            AuditoriaId = auditoria.ToString("D"),
            Titulo = HallazgoTitulo.Trim(),
            Condicion = HallazgoCondicion.Trim(),
            Criterio = HallazgoCriterio.Trim(),
            ArticuloId = articulo,
            Riesgo = HallazgoRiesgo,
            Recomendacion = HallazgoRecomendacion.Trim(),
            EvidenciaArchivoId = evidencia,
        };

        await EscribirAsync(
            "D14.RegistrarHallazgo",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.RegistrarHallazgoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito && r.Hallazgo is not null ? null : ErrorPorDefecto(r.Error, "No se pudo registrar el hallazgo."),
            r =>
            {
                Canal.Operativo.UltimoHallazgoAuditoriaId = r.Hallazgo.HallazgoId;
                ResumenHallazgo = $"Hallazgo {r.Hallazgo.HallazgoId} ({r.Hallazgo.Riesgo}) registrado en auditoría {r.Hallazgo.AuditoriaId}.";
                AvisarExito("Hallazgo registrado.");
            },
            ct);
    }

    [RelayCommand]
    private void SolicitarInforme()
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(InformeAuditoriaId, out var auditoria)
            || !FormatosOperativos.TryParseFechaIsoOpcional(InformePeriodoHasta, out var hasta)
            || string.IsNullOrWhiteSpace(InformeOpinion)
            || !FormatosOperativos.TryParseUuidOpcional(InformeArchivoId, out var archivo))
        {
            AvisarError("Verifique identificador de auditoría, opinión final y fecha opcional (DD/MM/AAAA).");
            return;
        }

        var solicitud = new EmitirInformeAuditoriaSolicitud
        {
            AuditoriaId = auditoria.ToString("D"),
            PeriodoHasta = hasta,
            Opinion = InformeOpinion.Trim(),
            ArchivoInformeId = archivo,
        };

        Confirmar(
            "Emitir informe final de auditoría",
            $"Se emitirá la opinión definitiva de la auditoría {solicitud.AuditoriaId}.",
            "Emitir informe",
            ct => EscribirAsync(
                "D14.EmitirInformeAuditoria",
                (id, token) =>
                {
                    solicitud.ComandoId = id;
                    return Cliente.EmitirInformeAuditoriaAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                },
                static r => r.Exito && r.Informe is not null ? null : ErrorPorDefecto(r.Error, "No se pudo emitir el informe."),
                r =>
                {
                    ResumenInforme = $"Informe emitido para auditoría {r.Informe.AuditoriaId} ({r.Informe.PeriodoDesde}..{r.Informe.PeriodoHasta}).";
                    AvisarExito("Informe final de auditoría emitido.");
                },
                ct));
    }

    private void LimpiarConsulta()
    {
        TablaHallazgos.Limpiar();
        ResumenAuditoria = string.Empty;
    }

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        CancelarConsultaActiva(ConsultarAuditoriaCommand);
    }

    protected override void AlLiberar()
    {
        CancelarConsultaActiva(ConsultarAuditoriaCommand);
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        ConsultaAuditoriaId = AuditorId = AuditorPersonaId = RegistroCalificacionSeps = ResumenAuditor =
            PeriodoDesde = PeriodoHasta = PlanControlId = PlanAnioTexto = PlanActividades = ResolucionId =
            VerificacionPlaAnioTexto = VerificacionPlaConclusion = HallazgoAuditoriaId = HallazgoTitulo =
            HallazgoCondicion = HallazgoCriterio = HallazgoArticuloId = HallazgoRecomendacion =
            HallazgoEvidenciaArchivoId = ResumenHallazgo = InformeAuditoriaId = InformePeriodoHasta =
            InformeOpinion = InformeArchivoId = ResumenInforme = string.Empty;
        AuditorTipo = "INTERNO";
        TipoAuditoria = "INTERNA";
        HallazgoRiesgo = "MEDIO";
        EsVerificacionPla = false;
        LimpiarConsulta();
    }
}
