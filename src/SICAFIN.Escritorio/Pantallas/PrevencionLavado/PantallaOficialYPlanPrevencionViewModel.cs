using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.PrevencionLavado;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Formulario modal para registrar al oficial de cumplimiento.</summary>
public sealed record FormularioOficialCumplimiento(PantallaOficialYPlanPrevencionViewModel Pantalla);

/// <summary>Formulario modal para planificar el año de prevención de lavado.</summary>
public sealed record FormularioPlanAnualPrevencion(PantallaOficialYPlanPrevencionViewModel Pantalla);

/// <summary>Formulario modal para registrar una capacitación en prevención de lavado.</summary>
public sealed record FormularioCapacitacionPrevencion(PantallaOficialYPlanPrevencionViewModel Pantalla);

/// <summary>Registro de oficial de cumplimiento, planificación anual y capacitaciones de prevención de lavado.</summary>
public sealed partial class PantallaOficialYPlanPrevencionViewModel : PantallaOperativaViewModel, IPantalla
{
    private CancellationTokenSource? _busquedaOficialCts;
    private string? _textoOficialConfirmado;

    /// <inheritdoc />
    public PantallaOficialYPlanPrevencionViewModel(CanalServicio canal) : base(canal)
    {
        AnioPlanTexto = Canal.Reloj.GetLocalNow().Year.ToString(CultureInfo.InvariantCulture);
        BuscadorOficial = new BuscadorSocioPredictivoViewModel(canal, SeleccionarOficialAsync, BuscarTextoOficialAsync);
        BuscadorOficial.PropertyChanged += AlCambiarTextoOficial;
        TablaPlanes.FilaSeleccionada += fila =>
        {
            if (fila.Id is { Length: > 0 } id)
            {
                CapPlanId = id;
                Canal.Operativo.UltimoPlanPrevencionId = id;
            }
        };
    }

    public BuscadorSocioPredictivoViewModel BuscadorOficial { get; }

    /// <inheritdoc />
    public string Titulo => "Oficial y plan de prevención";

    /// <inheritdoc />
    public string Modulo => "Cumplimiento";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.PlanificarYCapacitarEnPrevencion];


    private ServicioPrevencionDeLavado.ServicioPrevencionDeLavadoClient Cliente =>
        Canal.Cliente<ServicioPrevencionDeLavado.ServicioPrevencionDeLavadoClient>();

    public IReadOnlyList<OpcionPrevencion> Modalidades { get; } = [new("INTERNO", "Interno"), new("TERCERIZADO", "Tercerizado")];
    public IReadOnlyList<OpcionPrevencion> Calidades { get; } = [new("TITULAR", "Titular"), new("TEMPORAL", "Temporal")];

    public TablaTextoViewModel TablaPlanes { get; } = new("PLAN", "AÑO", "OFICIAL", "RESOLUCIÓN", "CAPACITACIONES");
    public ObservableCollection<OpcionResolucionOrganoCatalogo> ResolucionesDisponibles { get; } = [];

    [ObservableProperty] public partial OpcionResolucionOrganoCatalogo? ResolucionDesignacionSeleccionada { get; set; }
    [ObservableProperty] public partial OpcionResolucionOrganoCatalogo? ResolucionAprobacionSeleccionada { get; set; }

    // Consulta
    [ObservableProperty] public partial string FiltroAnioTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string LimiteTexto { get; set; } = "50";

    // Oficial de cumplimiento
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenContraparte))]
    public partial string ContraparteId { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenPersona))]
    public partial string PersonaId { get; set; } = string.Empty;

    [ObservableProperty] public partial string IdentificacionPersonaBusqueda { get; set; } = string.Empty;
    [ObservableProperty] public partial string NombrePersonaEncontrada { get; private set; } = string.Empty;
    [ObservableProperty] public partial string Modalidad { get; set; } = "INTERNO";
    [ObservableProperty] public partial string Calidad { get; set; } = "TITULAR";
    [ObservableProperty] public partial string ResolucionDesignacionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string NumeroCalificacionSeps { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaCalificacion { get; set; } = string.Empty;
    [ObservableProperty] public partial string CodigoUafe { get; set; } = string.Empty;
    [ObservableProperty] public partial string HorasPlaTexto { get; set; } = "20";
    [ObservableProperty] public partial string FechaImpedimentos { get; set; } = string.Empty;
    [ObservableProperty] public partial bool SepararAnterior { get; set; }
    [ObservableProperty] public partial string FechaSeparacionAnterior { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenOficial { get; private set; } = string.Empty;

    // Plan anual
    [ObservableProperty] public partial string AnioPlanTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResolucionAprobacionId { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenArchivoInformeAnual))]
    public partial string ArchivoInformeAnualId { get; set; } = string.Empty;

    [ObservableProperty] public partial bool IncluirOficialEnPlan { get; set; }
    [ObservableProperty] public partial string ResumenPlan { get; private set; } = string.Empty;

    // Capacitación
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenCapPlan))]
    public partial string CapPlanId { get; set; } = string.Empty;

    [ObservableProperty] public partial string Tema { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaCapacitacion { get; set; } = string.Empty;
    [ObservableProperty] public partial string HorasCapacitacionTexto { get; set; } = "4";
    [ObservableProperty] public partial string AsistentesTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenCapacitacion { get; private set; } = string.Empty;

    public string ResumenContraparte => FormatearResumenOpcional(
        ContraparteId,
        "Sin contraparte vinculada.",
        "Contraparte vinculada");

    public string ResumenPersona => string.IsNullOrWhiteSpace(PersonaId)
        ? "Sin persona vinculada."
        : string.IsNullOrWhiteSpace(NombrePersonaEncontrada)
            ? "Persona vinculada."
            : $"{NombrePersonaEncontrada}.";

    public string ResumenArchivoInformeAnual => FormatearResumenOpcional(
        ArchivoInformeAnualId,
        "Sin archivo de informe anual adjunto.",
        "Archivo informe anual");

    public string ResumenCapPlan => FormatearResumenOpcional(
        CapPlanId,
        "Sin plan seleccionado.",
        "Plan PLA seleccionado");

    private static string FormatearResumenOpcional(string valor, string vacio, string etiqueta) =>
        string.IsNullOrWhiteSpace(valor) ? vacio : $"{etiqueta}.";

    partial void OnIdentificacionPersonaBusquedaChanged(string value)
    {
        BuscarPersonaCommand.Cancel();
        PersonaId = NombrePersonaEncontrada = string.Empty;
    }

    partial void OnNombrePersonaEncontradaChanged(string value) => OnPropertyChanged(nameof(ResumenPersona));

    private void AlCambiarTextoOficial(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(BuscadorSocioPredictivoViewModel.Texto))
        {
            return;
        }

        _busquedaOficialCts?.Cancel();
        if (!string.Equals(BuscadorOficial.Texto, _textoOficialConfirmado, StringComparison.Ordinal))
        {
            _textoOficialConfirmado = null;
            PersonaId = NombrePersonaEncontrada = string.Empty;
        }
    }

    private Task SeleccionarOficialAsync(OpcionBusquedaSocio opcion)
    {
        if (UsuarioActualId is null || !PuedeEditar || string.IsNullOrWhiteSpace(opcion.PersonaId))
        {
            return Task.CompletedTask;
        }

        _busquedaOficialCts?.Cancel();
        _textoOficialConfirmado = opcion.Identificacion;
        BuscadorOficial.Texto = opcion.Identificacion;
        IdentificacionPersonaBusqueda = opcion.Identificacion;
        PersonaId = opcion.PersonaId;
        NombrePersonaEncontrada = opcion.NombreCompleto;
        if (!string.IsNullOrWhiteSpace(opcion.SocioId))
        {
            Canal.Operativo.UltimoSocioId = opcion.SocioId;
        }

        AvisarExito($"Persona seleccionada: {opcion.NombreCompleto}.");
        return Task.CompletedTask;
    }

    private async Task BuscarTextoOficialAsync(string texto)
    {
        if (UsuarioActualId is null || !PuedeEditar)
        {
            return;
        }

        IdentificacionPersonaBusqueda = texto;
        _busquedaOficialCts?.Cancel();
        _busquedaOficialCts?.Dispose();
        _busquedaOficialCts = new CancellationTokenSource();
        var token = _busquedaOficialCts.Token;

        try
        {
            await BuscarPersonaPorTextoAsync(texto, () => BuscadorOficial.Texto, token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // Se inició otra búsqueda o se editó el criterio.
        }
    }

    [RelayCommand]
    private void AbrirOficial()
    {
        if (PuedeEditar)
        {
            AbrirModalFlotante(new FormularioOficialCumplimiento(this), 720);
        }
    }

    [RelayCommand]
    private void AbrirPlanAnual()
    {
        if (PuedeEditar)
        {
            AbrirModalFlotante(new FormularioPlanAnualPrevencion(this), 640);
        }
    }

    [RelayCommand]
    private void AbrirCapacitacion(FilaTexto? fila)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (fila?.Id is { Length: > 0 } id)
        {
            TablaPlanes.Seleccionada = fila;
            CapPlanId = id;
            Canal.Operativo.UltimoPlanPrevencionId = id;
        }

        if (string.IsNullOrWhiteSpace(CapPlanId))
        {
            AvisarError("Seleccione un plan de prevención de la tabla para registrar la capacitación.");
            return;
        }

        AbrirModalFlotante(new FormularioCapacitacionPrevencion(this), 640);
    }

    partial void OnResolucionDesignacionSeleccionadaChanged(OpcionResolucionOrganoCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.ResolucionId) || string.IsNullOrWhiteSpace(ResolucionDesignacionId)))
        {
            ResolucionDesignacionId = value.ResolucionId;
        }
    }

    partial void OnResolucionAprobacionSeleccionadaChanged(OpcionResolucionOrganoCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.ResolucionId) || string.IsNullOrWhiteSpace(ResolucionAprobacionId)))
        {
            ResolucionAprobacionId = value.ResolucionId;
        }
    }

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        if (UsuarioActualId is null)
        {
            return;
        }

        var organosTask = ConsultasRapidasCanal.ListarSesionesYResolucionesAsync(Canal, Plazo(), ct);
        var consultaTask = ConsultarPlanesCommand.CanExecute(null) ? ConsultarPlanesCommand.ExecuteAsync(null) : Task.CompletedTask;
        await Task.WhenAll(organosTask, consultaTask);

        var (_, resoluciones, aviso) = await organosTask;
        ResolucionesDisponibles.Clear();
        foreach (var resolucion in resoluciones)
        {
            ResolucionesDisponibles.Add(resolucion);
        }

        ResolucionDesignacionSeleccionada = !string.IsNullOrWhiteSpace(ResolucionDesignacionId)
            ? ResolucionesDisponibles.FirstOrDefault(x => string.Equals(x.ResolucionId, ResolucionDesignacionId, StringComparison.OrdinalIgnoreCase))
            : ResolucionesDisponibles.FirstOrDefault();

        ResolucionAprobacionSeleccionada = !string.IsNullOrWhiteSpace(ResolucionAprobacionId)
            ? ResolucionesDisponibles.FirstOrDefault(x => string.Equals(x.ResolucionId, ResolucionAprobacionId, StringComparison.OrdinalIgnoreCase))
            : ResolucionesDisponibles.FirstOrDefault();

        if (!string.IsNullOrWhiteSpace(aviso))
        {
            PublicarAviso(TipoNotificacion.Advertencia, aviso);
        }
    }

    [RelayCommand]
    private Task BuscarPersonaAsync(CancellationToken ct) =>
        BuscarPersonaPorTextoAsync(IdentificacionPersonaBusqueda, () => IdentificacionPersonaBusqueda, ct);

    private async Task BuscarPersonaPorTextoAsync(string texto, Func<string> textoActual, CancellationToken ct)
    {
        var documento = texto.Trim();
        if (documento.Length < 5)
        {
            AvisarError("Ingrese un número de cédula o RUC válido para buscar.");
            return;
        }

        var tipoDocumento = documento.Length == 13 ? "R" : "C";
        var (socio, aviso) = await ConsultasRapidasCanal.BuscarPersonaPorIdentificacionAsync(
            Canal,
            tipoDocumento,
            documento,
            Plazo(),
            ct);
        ct.ThrowIfCancellationRequested();
        if (ct.IsCancellationRequested || !string.Equals(documento, textoActual().Trim(), StringComparison.Ordinal))
        {
            return;
        }
        if (socio is null)
        {
            PublicarAviso(TipoNotificacion.Advertencia, aviso ?? "No se encontró ninguna persona registrada con esa identificación.");
            return;
        }

        _textoOficialConfirmado = BuscadorOficial.Texto;
        PersonaId = socio.PersonaId;
        NombrePersonaEncontrada = socio.NombreCompleto;
        if (socio.EsSocio && !string.IsNullOrWhiteSpace(socio.SocioId))
        {
            Canal.Operativo.UltimoSocioId = socio.SocioId;
        }

        AvisarExito($"Persona seleccionada: {socio.NombreCompleto}.");
    }

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        var op = Canal.Operativo;
        ContraparteId = op.UltimaContraparteId ?? string.Empty;
        CapPlanId = op.UltimoPlanPrevencionId ?? string.Empty;
    }

    [RelayCommand]
    private Task ConsultarPlanesAsync(CancellationToken ct)
    {
        var anio = 0;
        if (!string.IsNullOrWhiteSpace(FiltroAnioTexto)
            && !FormatosOperativos.TryParseEntero(FiltroAnioTexto, 2000, 2100, out anio))
        {
            AvisarError("Ingrese un año válido (2000-2100) o déjelo vacío para consultar todos.");
            return Task.CompletedTask;
        }

        if (!FormatosOperativos.TryParseEntero(LimiteTexto, 1, 500, out var limite))
        {
            AvisarError("El límite debe estar entre 1 y 500.");
            return Task.CompletedTask;
        }

        return LeerAsync(
            token => Cliente.ConsultarPlanesPrevencionAsync(
                new ConsultarPlanesPrevencionSolicitud { Anio = anio, Limite = limite },
                deadline: Plazo(),
                cancellationToken: token),
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                TablaPlanes.Cargar(r.Planes.Select(p => new FilaTexto(
                    $"Plan anual {p.Anio}",
                    p.Anio.ToString(CultureInfo.InvariantCulture),
                    string.IsNullOrWhiteSpace(p.OficialId) ? "Sin oficial vinculado" : "Oficial vinculado",
                    string.IsNullOrWhiteSpace(p.ResolucionAprobacionId) ? "Sin resolución vinculada" : "Resolución vinculada",
                    $"{p.Capacitaciones.Count} sesión(es)",
                    p.PlanPlaId)));
                if (r.Planes.FirstOrDefault() is { } primero && string.IsNullOrWhiteSpace(CapPlanId))
                {
                    CapPlanId = primero.PlanPlaId;
                    Canal.Operativo.UltimoPlanPrevencionId = primero.PlanPlaId;
                }

                AvisarExito($"Se encontraron {r.Planes.Count} plan(es) de prevención.");
            },
            "No se pudieron consultar los planes de prevención.",
            ct,
            TablaPlanes.Limpiar);
    }

    private bool TryConstruirOficial(out DatosOficialCumplimientoEntrada oficial)
    {
        oficial = new DatosOficialCumplimientoEntrada();
        if (!FormatosOperativos.TryParseUuidOpcional(ContraparteId, out var contraparte)
            || !FormatosOperativos.TryParseUuidOpcional(PersonaId, out var persona)
            || !FormatosOperativos.TryParseUuid(ResolucionDesignacionId, out var resolucion)
            || !FormatosOperativos.TryParseFechaIso(FechaCalificacion, out var fechaCalif)
            || !FormatosOperativos.TryParseEntero(HorasPlaTexto, 0, 10_000, out var horas)
            || !FormatosOperativos.TryParseFechaIsoOpcional(FechaImpedimentos, out var fechaImp)
            || !FormatosOperativos.TryParseFechaIsoOpcional(FechaSeparacionAnterior, out var fechaSep))
        {
            AvisarError("Verifique resolución de designación, fecha de calificación (DD/MM/AAAA), horas PLA y identificador opcionales.");
            return false;
        }

        oficial = new DatosOficialCumplimientoEntrada
        {
            ContraparteId = contraparte,
            PersonaId = persona,
            Modalidad = Modalidad,
            Calidad = Calidad,
            ResolucionDesignacionId = resolucion.ToString("D"),
            NumeroCalificacionSeps = NumeroCalificacionSeps.Trim(),
            FechaCalificacion = fechaCalif,
            CodigoUafe = CodigoUafe.Trim(),
            HorasCapacitacionPla = horas,
            FechaVerificacionImpedimentos = fechaImp,
            SepararOficialAnterior = SepararAnterior,
            FechaSeparacionAnterior = fechaSep,
        };
        return true;
    }

    [RelayCommand]
    private async Task RegistrarOficialAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !TryConstruirOficial(out var oficial))
        {
            return;
        }

        var solicitud = new RegistrarOficialCumplimientoSolicitud { Oficial = oficial };
        await EscribirAsync(
            "D11.RegistrarOficialCumplimiento",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.RegistrarOficialCumplimientoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito ? null : ErrorPorDefecto(r.Error, "No se pudo registrar al oficial de cumplimiento."),
            r =>
            {
                Canal.Operativo.UltimaContraparteId = r.ContraparteId;
                ResumenOficial = $"Oficial registrado · Vigencia hasta {r.VigenciaHasta} ({r.MesesVigenciaAplicados} meses).";
                CerrarFormularioFlotanteAlExito();
                AvisarExito("Oficial de cumplimiento registrado.");
            },
            ct);
    }

    [RelayCommand]
    private async Task PlanificarPrevencionAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!FormatosOperativos.TryParseEntero(AnioPlanTexto, 2000, 2100, out var anio)
            || !FormatosOperativos.TryParseUuid(ResolucionAprobacionId, out var resolucion)
            || !FormatosOperativos.TryParseUuidOpcional(ArchivoInformeAnualId, out var informe))
        {
            AvisarError("Verifique año del plan y identificador de resolución aprobatoria.");
            return;
        }

        var solicitud = new PlanificarPrevencionSolicitud
        {
            Anio = anio,
            ResolucionAprobacionId = resolucion.ToString("D"),
            ArchivoInformeAnualId = informe,
        };
        if (IncluirOficialEnPlan)
        {
            if (!TryConstruirOficial(out var oficial))
            {
                return;
            }

            solicitud.OficialNuevo = oficial;
        }

        await EscribirAsync(
            "D11.PlanificarPrevencion",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.PlanificarPrevencionAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito ? null : ErrorPorDefecto(r.Error, "No se pudo planificar el año de prevención."),
            r =>
            {
                Canal.Operativo.UltimoPlanPrevencionId = r.PlanPlaId;
                CapPlanId = r.PlanPlaId;
                ResumenPlan = $"Plan anual {r.Anio} · Próxima revisión manual: {FechaVisible.Formatear(r.FechaProximaRevisionManual)}. {r.RecordatorioNormativo}".Trim();
                CerrarFormularioFlotanteAlExito();
                AvisarExito("Plan anual de prevención registrado.");
            },
            ct);
    }

    [RelayCommand]
    private async Task CapacitarPrevencionAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(CapPlanId, out var plan)
            || string.IsNullOrWhiteSpace(Tema)
            || !FormatosOperativos.TryParseFechaIso(FechaCapacitacion, out var fecha)
            || !FormatosOperativos.TryParseEntero(HorasCapacitacionTexto, 1, 500, out var horas)
            || !TryParsearAsistentes(AsistentesTexto, out var asistentes))
        {
            AvisarError("Verifique identificador del plan, tema, fecha (DD/MM/AAAA), horas y asistentes (contraparte_uuid|SI/NO).");
            return;
        }

        var solicitud = new CapacitarPrevencionSolicitud
        {
            PlanPlaId = plan.ToString("D"),
            Tema = Tema.Trim(),
            Fecha = fecha,
            Horas = horas,
        };
        solicitud.Asistentes.AddRange(asistentes);

        await EscribirAsync(
            "D11.CapacitarPrevencion",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.CapacitarPrevencionAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito ? null : ErrorPorDefecto(r.Error, "No se pudo registrar la capacitación."),
            r =>
            {
                Canal.Operativo.UltimoPlanPrevencionId = r.PlanPlaId;
                ResumenCapacitacion = $"Capacitación · {r.Tema} ({FechaVisible.Formatear(r.Fecha)}, {r.Horas} h) · {r.Asistentes.Count} asistente(s).";
                CerrarFormularioFlotanteAlExito();
                AvisarExito("Capacitación de prevención registrada.");
            },
            ct);
    }

    private static bool TryParsearAsistentes(string texto, out List<AsistenteCapacitacionContrato> lista)
    {
        lista = [];
        if (string.IsNullOrWhiteSpace(texto))
        {
            return false;
        }

        foreach (var linea in texto.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var partes = linea.Split('|', StringSplitOptions.TrimEntries);
            if (!FormatosOperativos.TryParseUuid(partes[0], out var contraparte))
            {
                return false;
            }

            var aprobada = partes.Length < 2
                || !partes[1].Equals("NO", StringComparison.OrdinalIgnoreCase);
            lista.Add(new AsistenteCapacitacionContrato
            {
                ContraparteId = contraparte.ToString("D"),
                Aprobada = aprobada,
            });
        }

        return lista.Count > 0;
    }

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        _busquedaOficialCts?.Cancel();
        CancelarConsultaActiva(ConsultarPlanesCommand, BuscarPersonaCommand);
    }

    protected override void AlLiberar()
    {
        BuscadorOficial.PropertyChanged -= AlCambiarTextoOficial;
        _busquedaOficialCts?.Cancel();
        _busquedaOficialCts?.Dispose();
        _busquedaOficialCts = null;
        CancelarConsultaActiva(ConsultarPlanesCommand, BuscarPersonaCommand);
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        _textoOficialConfirmado = null;
        BuscadorOficial.Texto = string.Empty;
        FiltroAnioTexto = ContraparteId = PersonaId = IdentificacionPersonaBusqueda =
            NombrePersonaEncontrada = ResolucionDesignacionId = NumeroCalificacionSeps =
            FechaCalificacion = CodigoUafe = FechaImpedimentos = FechaSeparacionAnterior = ResumenOficial =
            ResolucionAprobacionId = ArchivoInformeAnualId = ResumenPlan = CapPlanId = Tema =
            FechaCapacitacion = AsistentesTexto = ResumenCapacitacion = string.Empty;
        LimiteTexto = "50";
        HorasPlaTexto = "20";
        AnioPlanTexto = Canal.Reloj.GetLocalNow().Year.ToString(CultureInfo.InvariantCulture);
        HorasCapacitacionTexto = "4";
        Modalidad = "INTERNO";
        Calidad = "TITULAR";
        SepararAnterior = IncluirOficialEnPlan = false;
        ResolucionDesignacionSeleccionada = null;
        ResolucionAprobacionSeleccionada = null;
        TablaPlanes.Limpiar();
    }
}
