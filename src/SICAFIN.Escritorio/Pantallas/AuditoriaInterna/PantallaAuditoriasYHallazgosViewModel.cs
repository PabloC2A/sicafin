using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.AuditoriaInterna;
using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Planificación, registro de auditor, hallazgos e informe de auditoría interna.</summary>
public sealed partial class PantallaAuditoriasYHallazgosViewModel : PantallaOperativaViewModel, IPantalla
{
    public PantallaAuditoriasYHallazgosViewModel(CanalServicio canal) : base(canal)
    {
        BuscadorAuditor = new BuscadorSocioPredictivoViewModel(canal, SeleccionarAuditorAsync, BuscarTextoAuditorAsync);
        BuscadorAuditor.PropertyChanged += AlCambiarTextoAuditor;
        TablaHallazgos.FilaSeleccionada += fila =>
        {
            if (fila.Id is { Length: > 0 } id)
            {
                Canal.Operativo.UltimoHallazgoAuditoriaId = id;
            }
        };
    }

    /// <summary>Buscador predictivo de la persona auditora.</summary>
    public BuscadorSocioPredictivoViewModel BuscadorAuditor { get; }

    private string? _auditoriaConsultada;
    private string? _textoAuditorConfirmado;

    [ObservableProperty] public partial int TotalHallazgos { get; private set; }
    [ObservableProperty] public partial int HallazgosRiesgoAlto { get; private set; }
    [ObservableProperty] public partial int TotalEvidencias { get; private set; }

    /// <inheritdoc />
    public string Titulo => "Auditorías y hallazgos";

    /// <inheritdoc />
    public string Modulo => "Auditoría interna";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.PlanificarYEjecutarAuditoria];


    private ListadoAuditoriaViewModel? _listado;
    public ListadoAuditoriaViewModel Listado => _listado ??= new(
        [new(string.Empty, "Todos"), new("INTERNA", "Interna"), new("EXTERNA_ANUAL", "Externa anual"), new("ARQUEO", "Arqueo"), new("REVISION_CARTERA", "Revisión de cartera"), new("INSPECCION_SEPS", "Inspección SEPS")],
        (busqueda, filtro, pagina, tamanoPagina, ct) => Cliente.ListarAuditoriasAsync(
            new ListarAuditoriasSolicitud { Busqueda = busqueda, Filtro = filtro, Pagina = pagina, TamanoPagina = tamanoPagina },
            deadline: Plazo(), cancellationToken: ct),
        async id =>
        {
            ConsultaAuditoriaId = id;
            await ConsultarAuditoriaCommand.ExecuteAsync(null);
        },
        () => ConsultaAuditoriaId = string.Empty,
        () => VersionSesion, EsSesionVigente, () => UsuarioActualId is not null, () => Canal.SesionBloqueada, NotificarErrorSesion);

    private ServicioAuditoriaInterna.ServicioAuditoriaInternaClient Cliente =>
        Canal.Cliente<ServicioAuditoriaInterna.ServicioAuditoriaInternaClient>();

    public IReadOnlyList<string> TiposAuditor { get; } = ["INTERNO", "EXTERNO"];
    public IReadOnlyList<string> TiposAuditoria { get; } = ["INTERNA", "EXTERNA", "ESPECIAL"];
    public IReadOnlyList<string> NivelesRiesgo { get; } = ["BAJO", "MEDIO", "ALTO", "CRITICO"];

    public TablaTextoViewModel TablaHallazgos { get; } = new("REFERENCIA", "TÍTULO", "RIESGO", "CRITERIO", "EVIDENCIAS");

    // Consulta
    [ObservableProperty] public partial string ConsultaAuditoriaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenAuditoria { get; private set; } = string.Empty;

    // Auditor
    [NotifyPropertyChangedFor(nameof(ResumenAuditorSeleccionado))]
    [ObservableProperty] public partial string AuditorId { get; set; } = string.Empty;
    [NotifyPropertyChangedFor(nameof(ResumenPersonaAuditora))]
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
    [NotifyPropertyChangedFor(nameof(ResumenHallazgoAuditoria))]
    [ObservableProperty] public partial string HallazgoAuditoriaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string HallazgoTitulo { get; set; } = string.Empty;
    [ObservableProperty] public partial string HallazgoCondicion { get; set; } = string.Empty;
    [ObservableProperty] public partial string HallazgoCriterio { get; set; } = string.Empty;
    [NotifyPropertyChangedFor(nameof(ResumenHallazgoArticulo))]
    [ObservableProperty] public partial string HallazgoArticuloId { get; set; } = string.Empty;
    [ObservableProperty] public partial string HallazgoRiesgo { get; set; } = "MEDIO";
    [ObservableProperty] public partial string HallazgoRecomendacion { get; set; } = string.Empty;
    [ObservableProperty] public partial string HallazgoEvidenciaArchivoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenHallazgo { get; private set; } = string.Empty;

    // Informe final
    [NotifyPropertyChangedFor(nameof(ResumenInformeAuditoria))]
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
            token =>
            {
                LimpiarConsulta();
                return Cliente.ConsultarAuditoriaAsync(
                    new ConsultarAuditoriaSolicitud { AuditoriaId = auditoria.ToString("D") },
                    deadline: Plazo(),
                    cancellationToken: token);
            },
            static r => r.Exito && r.Auditoria is not null,
            static r => r.Error,
            r =>
            {
                var a = r.Auditoria;
                _auditoriaConsultada = a.AuditoriaId;
                Canal.Operativo.UltimaAuditoriaId = a.AuditoriaId;
                Canal.Operativo.UltimoAuditorId = AuditorId = a.AuditorId;
                HallazgoAuditoriaId = InformeAuditoriaId = a.AuditoriaId;
                TotalHallazgos = a.Hallazgos.Count;
                HallazgosRiesgoAlto = a.Hallazgos.Count(h => h.Riesgo is "ALTO" or "CRITICO");
                TotalEvidencias = a.Hallazgos.Sum(h => h.Evidencias.Count);
                TablaHallazgos.Cargar(a.Hallazgos.Select(h => new FilaTexto(
                    ReferenciaAuditoria.Corta(h.HallazgoId),
                    h.Titulo,
                    ReferenciaAuditoria.Etiqueta(h.Riesgo),
                    h.Criterio,
                    h.Evidencias.Count.ToString(CultureInfo.InvariantCulture),
                    h.HallazgoId)));
                if (a.Hallazgos.FirstOrDefault() is { } primero)
                {
                    Canal.Operativo.UltimoHallazgoAuditoriaId = primero.HallazgoId;
                }

                ResumenAuditoria = $"Auditoría {ReferenciaAuditoria.Corta(a.AuditoriaId)} · {ReferenciaAuditoria.Etiqueta(a.TipoAuditoria)} · {FechaVisible.Formatear(a.PeriodoDesde)} a {FechaVisible.Formatear(a.PeriodoHasta)} · Opinión {(string.IsNullOrEmpty(a.Opinion) ? "Pendiente" : a.Opinion)}.";
                AvisarExito($"Auditoría consultada con {a.Hallazgos.Count} hallazgo(s).");
            },
            "No se pudo consultar el detalle de la auditoría.",
            ct,
            LimpiarConsulta);
    }

    [RelayCommand]
    private async Task RegistrarAuditorAsync(CancellationToken ct)
    {
        if (!PuedeEscribir)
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
                ResumenAuditor = $"Auditor {ReferenciaAuditoria.Corta(r.Auditor.AuditorId)} ({ReferenciaAuditoria.Etiqueta(r.Auditor.Tipo)}) · Calificación SEPS {r.Auditor.RegistroCalificacionSeps} · Actualizado: {(r.Auditor.FueActualizado ? "Sí" : "No")}.";
                AvisarExito("Auditor registrado o actualizado.");
            },
            ct);
    }

    [RelayCommand]
    private async Task AbrirAuditoriaAsync(CancellationToken ct)
    {
        if (!PuedeEscribir)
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
                AvisarExito($"Auditoría {ReferenciaAuditoria.Corta(a.AuditoriaId)} abierta.");
            },
            ct);
    }

    [RelayCommand]
    private async Task RegistrarHallazgoAsync(CancellationToken ct)
    {
        if (!PuedeEscribir)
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
                ResumenHallazgo = $"Hallazgo: {r.Hallazgo.Titulo} · Riesgo {ReferenciaAuditoria.Etiqueta(r.Hallazgo.Riesgo)} · Auditoría {ReferenciaAuditoria.Corta(r.Hallazgo.AuditoriaId)}.";
                AvisarExito("Hallazgo registrado.");
            },
            ct);
    }

    [RelayCommand]
    private void SolicitarInforme()
    {
        if (!PuedeEscribir)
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
            $"Se emitirá la opinión definitiva de la auditoría {ReferenciaAuditoria.Corta(solicitud.AuditoriaId)}.",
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
                    ResumenInforme = $"Informe emitido para auditoría {ReferenciaAuditoria.Corta(r.Informe.AuditoriaId)} ({FechaVisible.Formatear(r.Informe.PeriodoDesde)} a {FechaVisible.Formatear(r.Informe.PeriodoHasta)}).";
                    AvisarExito("Informe final de auditoría emitido.");
                },
                ct));
    }

    partial void OnInformeAuditoriaIdChanged(string value) => CancelarConfirmacion();
    partial void OnInformeOpinionChanged(string value) => CancelarConfirmacion();
    partial void OnInformePeriodoHastaChanged(string value) => CancelarConfirmacion();
    partial void OnInformeArchivoIdChanged(string value) => CancelarConfirmacion();

    partial void OnConsultaAuditoriaIdChanged(string value)
    {
        CancelarConsultaActiva(ConsultarAuditoriaCommand);
        LimpiarConsulta();
    }

    private void LimpiarConsulta()
    {
        if (_auditoriaConsultada is not null)
        {
            if (HallazgoAuditoriaId == _auditoriaConsultada)
            {
                HallazgoAuditoriaId = string.Empty;
            }

            if (InformeAuditoriaId == _auditoriaConsultada)
            {
                InformeAuditoriaId = string.Empty;
            }
        }
        _auditoriaConsultada = null;
        TotalHallazgos = HallazgosRiesgoAlto = TotalEvidencias = 0;
        TablaHallazgos.Limpiar();
        ResumenAuditoria = string.Empty;
    }

    protected override void AlCambiarUsuario()
    {
        _listado?.Limpiar();
        ResolucionesDisponibles = [new(string.Empty, "Sin resolución vinculada")];
        base.AlCambiarUsuario();
        CancelarConsultaActiva(ConsultarAuditoriaCommand);
    }

    protected override void AlLiberar()
    {
        _listado?.Limpiar();
        BuscadorAuditor.PropertyChanged -= AlCambiarTextoAuditor;
        AlDesmontarVista();
        base.AlLiberar();
    }

    internal void AlDesmontarVista()
    {
        BuscarAuditorCommand.Cancel();
        CancelarConsultaActiva(ConsultarAuditoriaCommand);
        CancelarConfirmacion();
    }

    protected override void LimpiarFormulario()
    {
        BuscarAuditorCommand.Cancel();
        _textoAuditorConfirmado = null;
        BuscadorAuditor.Texto = string.Empty;
        IdentificacionAuditorBusqueda = NombreAuditorEncontrado = string.Empty;
        MostrarCapturaAuditor = false;
        ResolucionSeleccionada = null;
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

    /// <summary>Opciones disponibles para el formulario.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<OpcionResolucionOrganoCatalogo> ResolucionesDisponibles { get; private set; } = [new(string.Empty, "Sin resolución vinculada")];

    /// <summary>Opción elegida en el formulario.</summary>
    [ObservableProperty]
    public partial OpcionResolucionOrganoCatalogo? ResolucionSeleccionada { get; set; }

    partial void OnResolucionSeleccionadaChanged(OpcionResolucionOrganoCatalogo? oldValue, OpcionResolucionOrganoCatalogo? newValue)
    {
        if (newValue is not null && (!string.IsNullOrWhiteSpace(newValue.ResolucionId) || string.IsNullOrWhiteSpace(ResolucionId)))
        {
            ResolucionId = newValue.ResolucionId;
        }
        else if (newValue is not null && oldValue is not null && ResolucionId == oldValue.ResolucionId)
        {
            ResolucionId = string.Empty;
        }
    }


    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        var version = VersionSesion;
        var (_, resoluciones, aviso) = await ConsultasRapidasCanal.ListarSesionesYResolucionesAsync(Canal, Plazo(), ct);
        if (ct.IsCancellationRequested || !EsSesionVigente(version))
        {
            return;
        }

        ResolucionesDisponibles = [new(string.Empty, "Sin resolución vinculada"), .. resoluciones];
        ResolucionSeleccionada = ResolucionesDisponibles.FirstOrDefault(opcion => opcion.ResolucionId == ResolucionId);
        if (!string.IsNullOrWhiteSpace(aviso))
        {
            PublicarAviso(TipoNotificacion.Advertencia, aviso);
        }
    }


    /// <summary>Cédula o RUC para buscar en el registro de personas.</summary>
    [ObservableProperty]
    public partial string IdentificacionAuditorBusqueda { get; set; } = string.Empty;

    /// <summary>Nombre de la persona encontrada.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenPersonaAuditora))]
    public partial string NombreAuditorEncontrado { get; private set; } = string.Empty;

    /// <summary>Persona vinculada al formulario.</summary>
    public string ResumenPersonaAuditora => string.IsNullOrWhiteSpace(AuditorPersonaId)
        ? string.Empty
        : string.IsNullOrWhiteSpace(NombreAuditorEncontrado) ? "Persona auditora seleccionada." : NombreAuditorEncontrado;

    partial void OnIdentificacionAuditorBusquedaChanged(string value)
    {
        BuscarAuditorCommand.Cancel();
        MostrarCapturaAuditor = false;
        NombreAuditorEncontrado = string.Empty;
        AuditorPersonaId = string.Empty;
        AuditorId = string.Empty;
    }

    private void AlCambiarTextoAuditor(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(BuscadorSocioPredictivoViewModel.Texto))
        {
            return;
        }

        if (!string.Equals(BuscadorAuditor.Texto, _textoAuditorConfirmado, StringComparison.Ordinal))
        {
            _textoAuditorConfirmado = null;
            IdentificacionAuditorBusqueda = BuscadorAuditor.Texto;
        }
    }

    private Task SeleccionarAuditorAsync(OpcionBusquedaSocio opcion)
    {
        if (!PuedeEscribir || string.IsNullOrWhiteSpace(opcion.PersonaId))
        {
            return Task.CompletedTask;
        }

        BuscarAuditorCommand.Cancel();
        _textoAuditorConfirmado = opcion.Identificacion;
        BuscadorAuditor.Texto = opcion.Identificacion;
        IdentificacionAuditorBusqueda = opcion.Identificacion;
        MostrarCapturaAuditor = false;
        AuditorPersonaId = opcion.PersonaId;
        NombreAuditorEncontrado = opcion.NombreCompleto;
        return Task.CompletedTask;
    }

    private Task BuscarTextoAuditorAsync(string texto)
    {
        IdentificacionAuditorBusqueda = texto;
        return string.IsNullOrWhiteSpace(texto) || !PuedeEscribir
            ? Task.CompletedTask
            : BuscarAuditorCommand.ExecuteAsync(null);
    }

    [RelayCommand]
    private async Task BuscarAuditorAsync(CancellationToken ct)
    {
        var version = VersionSesion;
        var documento = IdentificacionAuditorBusqueda.Trim();
        if (documento.Length is not (10 or 13) || !documento.All(char.IsAsciiDigit))
        {
            PublicarAviso(TipoNotificacion.Advertencia, "Ingrese una cédula o RUC válido.");
            return;
        }

        AuditorPersonaId = NombreAuditorEncontrado = string.Empty;
        var tipoDocumento = documento.Length == 13 ? "R" : "C";
        var (persona, aviso) = await ConsultasRapidasCanal.BuscarPersonaPorIdentificacionAsync(
            Canal, tipoDocumento, documento, Plazo(), ct);
        if (ct.IsCancellationRequested || !EsSesionVigente(version))
        {
            return;
        }

        if (persona is null || string.IsNullOrWhiteSpace(persona.PersonaId))
        {
            MostrarCapturaAuditor = aviso is not null;
            PublicarAviso(TipoNotificacion.Advertencia, aviso ?? "No se encontró una persona con esa identificación.");
            return;
        }

        MostrarCapturaAuditor = false;
        AuditorPersonaId = persona.PersonaId;
        NombreAuditorEncontrado = persona.NombreCompleto;
    }


    /// <summary>Resumen de la referencia usada en la operación.</summary>
    public string ResumenAuditorSeleccionado => string.IsNullOrWhiteSpace(AuditorId)
        ? "Nuevo auditor."
        : $"Auditor seleccionado · {ReferenciaAuditoria.Corta(AuditorId)}.";


    /// <summary>Resumen de la referencia usada en la operación.</summary>
    public string ResumenHallazgoAuditoria => string.IsNullOrWhiteSpace(HallazgoAuditoriaId)
        ? "Consulte una auditoría o cargue la última de la sesión."
        : $"Auditoría seleccionada · {ReferenciaAuditoria.Corta(HallazgoAuditoriaId)}.";


    /// <summary>Resumen de la referencia usada en la operación.</summary>
    public string ResumenHallazgoArticulo => string.IsNullOrWhiteSpace(HallazgoArticuloId)
        ? "Sin artículo normativo vinculado."
        : "Artículo normativo vinculado.";


    /// <summary>Resumen de la referencia usada en la operación.</summary>
    public string ResumenInformeAuditoria => string.IsNullOrWhiteSpace(InformeAuditoriaId)
        ? "Consulte una auditoría o cargue la última de la sesión."
        : $"Auditoría seleccionada · {ReferenciaAuditoria.Corta(InformeAuditoriaId)}.";


    /// <summary>Ofrece la referencia manual si la consulta no está disponible.</summary>
    [ObservableProperty]
    public partial bool MostrarCapturaAuditor { get; private set; }

}
