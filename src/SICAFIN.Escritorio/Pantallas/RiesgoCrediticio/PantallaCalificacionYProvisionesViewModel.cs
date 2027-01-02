using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.RiesgoCrediticio;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Resumen agrupado por categoría de riesgo al calificar cartera.</summary>
public sealed record FilaCategoriaCarteraTabla(
    string Categoria,
    int CantidadCreditos,
    string SaldoTotal,
    string BaseProvision,
    string ProvisionRequerida,
    string ProvisionConstituida);

/// <summary>Renglón del informe de calificación de activos de riesgo.</summary>
public sealed record FilaLineaInformeRiesgoTabla(
    int Renglon,
    string TipoActivo,
    string Categoria,
    string Agrupacion,
    string Saldo,
    string ProvisionRequerida,
    string ProvisionConstituida,
    string AjusteRequerido);

/// <summary>Tipo de activo con código de contrato y etiqueta legible para la selección.</summary>
public sealed record OpcionTipoActivoRiesgo(string Codigo, string Etiqueta);

/// <summary>Calificación y provisión de cartera, otros activos e informes trimestrales.</summary>
public sealed partial class PantallaCalificacionYProvisionesViewModel(CanalServicio canal)
    : PantallaEscrituraViewModel(canal), IPantalla
{
    internal void AlDesmontarVista()
    {
        CancelarConsultaActiva(ConsultarInformeCommand);
        CancelarConsultaInformes();
    }

    private readonly List<FilaCategoriaCarteraTabla> _categorias = [];
    private readonly List<FilaLineaInformeRiesgoTabla> _renglones = [];
    private bool _actualizandoInformeConsultado;

    /// <inheritdoc />
    public string Titulo => "Calificación, provisiones e informes";

    /// <inheritdoc />
    public string Modulo => "Riesgo de cartera";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } =
    [
        CatalogoPermisos.CalificarYProvisionarCartera,
        CatalogoPermisos.CalificarOtrosActivosDeRiesgo,
        CatalogoPermisos.ElaborarInformeDeCalificacion,
    ];


    public IReadOnlyList<OpcionTipoActivoRiesgo> TiposOtroActivo { get; } =
    [
        new("INVERSION", "Inversión"),
        new("CUENTA_POR_COBRAR", "Cuenta por cobrar"),
        new("DACION_PAGO", "Dación en pago"),
        new("OTRO", "Otro activo"),
    ];

    public ObservableCollection<OpcionCuentaContableCatalogo> CuentasContablesDisponibles { get; } =
        [new OpcionCuentaContableCatalogo(string.Empty, "Seleccione una cuenta contable")];

    public ObservableCollection<OpcionUsuarioCatalogo> UsuariosDisponibles { get; } =
        [new OpcionUsuarioCatalogo(string.Empty, "Seleccione un representante")];

    public ObservableCollection<OpcionResolucionOrganoCatalogo> ResolucionesDisponibles { get; } =
        [new OpcionResolucionOrganoCatalogo(string.Empty, "Seleccione una resolución")];

    public PaginadorLista<FilaCategoriaCarteraTabla> PaginadorCategorias { get; } = new(8);
    public PaginadorLista<FilaLineaInformeRiesgoTabla> PaginadorRenglones { get; } = new(8);

    [ObservableProperty] public partial int IndicePestana { get; set; }
    [ObservableProperty] public partial bool PuedeCalificarCartera { get; private set; } = true;
    [ObservableProperty] public partial bool PuedeCalificarOtros { get; private set; } = true;
    [ObservableProperty] public partial bool PuedeInforme { get; private set; } = true;

    // --- Tab 0: Calificar cartera ---
    [ObservableProperty] public partial string FechaCorteCartera { get; set; } = string.Empty;
    [ObservableProperty] public partial string GlosaCartera { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenCartera { get; private set; } = string.Empty;

    // --- Tab 1: Otros activos ---
    [ObservableProperty] public partial string FechaCorteActivo { get; set; } = string.Empty;
    [ObservableProperty] public partial string TipoActivo { get; set; } = "INVERSION";
    [ObservableProperty]
    public partial OpcionTipoActivoRiesgo? TipoActivoSeleccionado { get; set; } =
        new("INVERSION", "Inversión");
    [ObservableProperty] public partial OpcionCuentaContableCatalogo? CuentaActivoSeleccionada { get; set; }
    [ObservableProperty] public partial string CuentaActivoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string SaldoActivoTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string DiasMoraActivoTexto { get; set; } = "0";
    [ObservableProperty] public partial string FechaExigibilidadActivo { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenInversionActivo))]
    public partial string InversionActivoId { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenDacionActivo))]
    public partial string DacionActivoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ReferenciaActivo { get; set; } = string.Empty;
    [ObservableProperty] public partial string CategoriaCualitativa { get; set; } = string.Empty;
    [ObservableProperty] public partial bool ExentoActivo { get; set; }
    [ObservableProperty] public partial string FundamentoActivo { get; set; } = string.Empty;
    [ObservableProperty] public partial bool TieneProvisionManual { get; set; }
    [ObservableProperty] public partial string ProvisionManualTexto { get; set; } = "0.00";
    [ObservableProperty] public partial string ResumenOtroActivo { get; private set; } = string.Empty;

    // --- Tab 2: Informes ---
    [ObservableProperty] public partial string FechaCorteInforme { get; set; } = string.Empty;
    [ObservableProperty] public partial bool GenerarAsientoAjuste { get; set; }
    [ObservableProperty] public partial string GlosaAjusteInforme { get; set; } = string.Empty;
    [ObservableProperty] public partial string InformeId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionUsuarioCatalogo? RepresentanteFirmanteSeleccionado { get; set; }
    [ObservableProperty] public partial string FirmadoRepresentanteId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionResolucionOrganoCatalogo? ResolucionDirectivoSeleccionada { get; set; }
    [ObservableProperty] public partial string ResolucionDirectivoId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionResolucionOrganoCatalogo? ResolucionControlSeleccionada { get; set; }
    [ObservableProperty] public partial string ResolucionControlId { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenArchivoInforme))]
    public partial string ArchivoInformeId { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenAsientoInforme))]
    public partial string AsientoInformeId { get; set; } = string.Empty;
    [ObservableProperty] public partial string RecomendacionesInforme { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaPresentacionInforme { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenInforme { get; private set; } = string.Empty;

    public string ResumenInversionActivo => string.IsNullOrWhiteSpace(InversionActivoId)
        ? "Sin inversión vinculada (opcional)."
        : "Inversión de tesorería vinculada desde la sesión.";

    public string ResumenDacionActivo => string.IsNullOrWhiteSpace(DacionActivoId)
        ? "Sin dación en pago vinculada (opcional)."
        : "Dación en pago vinculada desde la sesión.";

    public string ResumenArchivoInforme => string.IsNullOrWhiteSpace(ArchivoInformeId)
        ? "No hay adjuntos asociados al informe. La aprobación requiere un archivo ya vinculado."
        : "Archivo asociado al informe de calificación.";

    public string ResumenAsientoInforme => !string.IsNullOrWhiteSpace(AsientoInformeId) || !string.IsNullOrWhiteSpace(Canal.Operativo.UltimoAsientoId)
        ? "Asiento contable de ajuste vinculado desde la sesión."
        : "Sin asiento de ajuste vinculado (opcional).";

    partial void OnInformeIdChanged(string value)
    {
        if (_actualizandoInformeConsultado)
        {
            return;
        }

        CancelarConsultaActiva(ConsultarInformeCommand);
        LimpiarInforme();
    }

    partial void OnCuentaActivoSeleccionadaChanged(OpcionCuentaContableCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.CuentaContableId) || string.IsNullOrWhiteSpace(CuentaActivoId)))
        {
            CuentaActivoId = value.CuentaContableId;
        }
    }

    partial void OnTipoActivoSeleccionadoChanged(OpcionTipoActivoRiesgo? value)
    {
        if (value is not null && TipoActivo != value.Codigo)
        {
            TipoActivo = value.Codigo;
        }
    }

    partial void OnTipoActivoChanged(string value)
    {
        if (TipoActivoSeleccionado?.Codigo == value)
        {
            return;
        }

        TipoActivoSeleccionado = TiposOtroActivo.FirstOrDefault(tipo => tipo.Codigo == value)
            ?? TiposOtroActivo[0];
    }

    partial void OnRepresentanteFirmanteSeleccionadoChanged(OpcionUsuarioCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.UsuarioId) || string.IsNullOrWhiteSpace(FirmadoRepresentanteId)))
        {
            FirmadoRepresentanteId = value.UsuarioId;
        }
    }

    partial void OnResolucionDirectivoSeleccionadaChanged(OpcionResolucionOrganoCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.ResolucionId) || string.IsNullOrWhiteSpace(ResolucionDirectivoId)))
        {
            ResolucionDirectivoId = value.ResolucionId;
        }
    }

    partial void OnResolucionControlSeleccionadaChanged(OpcionResolucionOrganoCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.ResolucionId) || string.IsNullOrWhiteSpace(ResolucionControlId)))
        {
            ResolucionControlId = value.ResolucionId;
        }
    }

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        var version = VersionSesion;
        if (PuedeInforme)
        {
            await IniciarConsultaInformesAsync(1, ct);
            if (!EsSesionVigente(version))
            {
                return;
            }
        }

        var (cuentas, _) = await ConsultasRapidasCanal.ListarCuentasContablesAsync(Canal, Plazo(), ct);
        if (!EsSesionVigente(version))
        {
            return;
        }
        CuentasContablesDisponibles.Clear();
        CuentasContablesDisponibles.Add(new OpcionCuentaContableCatalogo(string.Empty, "Seleccione una cuenta contable"));
        foreach (var cuenta in cuentas)
        {
            CuentasContablesDisponibles.Add(cuenta);
        }

        if (string.IsNullOrWhiteSpace(CuentaActivoId))
        {
            CuentaActivoSeleccionada = CuentasContablesDisponibles[0];
        }

        var (usuarios, _) = await ConsultasRapidasCanal.ListarUsuariosActivosAsync(Canal, Plazo(), ct);
        if (!EsSesionVigente(version))
        {
            return;
        }
        UsuariosDisponibles.Clear();
        UsuariosDisponibles.Add(new OpcionUsuarioCatalogo(string.Empty, "Seleccione un representante"));
        foreach (var usuario in usuarios)
        {
            UsuariosDisponibles.Add(usuario);
        }

        if (string.IsNullOrWhiteSpace(FirmadoRepresentanteId))
        {
            RepresentanteFirmanteSeleccionado = UsuariosDisponibles[0];
        }

        var (_, resoluciones, _) = await ConsultasRapidasCanal.ListarSesionesYResolucionesAsync(Canal, Plazo(), ct);
        if (!EsSesionVigente(version))
        {
            return;
        }
        ResolucionesDisponibles.Clear();
        ResolucionesDisponibles.Add(new OpcionResolucionOrganoCatalogo(string.Empty, "Seleccione una resolución"));
        foreach (var resolucion in resoluciones)
        {
            ResolucionesDisponibles.Add(resolucion);
        }

        if (string.IsNullOrWhiteSpace(ResolucionDirectivoId))
        {
            ResolucionDirectivoSeleccionada = ResolucionesDisponibles[0];
        }

        if (string.IsNullOrWhiteSpace(ResolucionControlId))
        {
            ResolucionControlSeleccionada = ResolucionesDisponibles[0];
        }
    }

    /// <inheritdoc />
    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        EstablecerAutorizacion(
            sesion.TieneCapacidad(CatalogoPermisos.CalificarYProvisionarCartera),
            sesion.TieneCapacidad(CatalogoPermisos.CalificarOtrosActivosDeRiesgo),
            sesion.TieneCapacidad(CatalogoPermisos.ElaborarInformeDeCalificacion));
    }

    internal void EstablecerAutorizacion(bool puedeCalificarCartera, bool puedeCalificarOtros, bool puedeInforme)
    {
        PuedeCalificarCartera = puedeCalificarCartera;
        PuedeCalificarOtros = puedeCalificarOtros;
        PuedeInforme = puedeInforme;
        if (!puedeInforme)
        {
            InvalidarListadoInformes();
        }
        IndicePestana = puedeCalificarCartera ? 0 : puedeCalificarOtros ? 1 : 2;
    }

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        if (Canal.Operativo.UltimaInversionId is { Length: > 0 } invId)
        {
            InversionActivoId = invId;
        }

        if (Canal.Operativo.UltimoInformeCalificacionId is { Length: > 0 } informeId)
        {
            InformeId = informeId;
        }

        if (Canal.Operativo.UltimoAsientoId is { Length: > 0 } asientoId)
        {
            AsientoInformeId = asientoId;
        }
    }

    [RelayCommand]
    private async Task CalificarCarteraAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeCalificarCartera)
        {
            return;
        }

        if (!FormatosOperativos.TryParseFechaIso(FechaCorteCartera, out var fecha))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese la fecha de corte en formato DD/MM/AAAA.");
            return;
        }

        var solicitud = new CalificarCarteraSolicitud
        {
            FechaCorte = fecha,
            Glosa = GlosaCartera.Trim(),
        };

        await EjecutarEscrituraAsync(
            "D7.CalificarCartera",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioRiesgoYProvisiones.ServicioRiesgoYProvisionesClient>()
                    .CalificarCarteraAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Calificacion is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo calificar la cartera." },
            r =>
            {
                var c = r.Calificacion!;
                Canal.Operativo.UltimoPeriodoContableId = c.PeriodoContableId;
                if (!string.IsNullOrWhiteSpace(c.AsientoId))
                {
                    Canal.Operativo.UltimoAsientoId = c.AsientoId;
                }

                _categorias.Clear();
                foreach (var cat in c.ResumenPorCategoria)
                {
                    _categorias.Add(new FilaCategoriaCarteraTabla(
                        EtiquetaCategoria(cat.Categoria),
                        cat.CantidadCreditos,
                        FormatosOperativos.FormatearDolares(cat.SaldoTotal?.Centavos ?? 0),
                        FormatosOperativos.FormatearDolares(cat.BaseProvision?.Centavos ?? 0),
                        FormatosOperativos.FormatearDolares(cat.ProvisionRequerida?.Centavos ?? 0),
                        FormatosOperativos.FormatearDolares(cat.ProvisionConstituida?.Centavos ?? 0)));
                }

                PaginadorCategorias.RefrescarFuente(_categorias);
                ResumenCartera =
                    $"Corte {FechaVisible.Formatear(c.FechaCorte)} · Créditos: {c.TotalCreditosCalificados} · Saldo {FormatosOperativos.FormatearDolares(c.SaldoTotal?.Centavos ?? 0)} · " +
                    $"Requerida {FormatosOperativos.FormatearDolares(c.ProvisionRequeridaTotal?.Centavos ?? 0)} · " +
                    $"Contabilizada {FormatosOperativos.FormatearDolares(c.ProvisionContabilizada?.Centavos ?? 0)} · Asiento {c.NumeroAsiento}";
                PublicarAviso(TipoNotificacion.Exito, $"Cartera calificada al {FechaVisible.Formatear(c.FechaCorte)}.");
            },
            ct);
    }

    [RelayCommand]
    private async Task CalificarOtroActivoAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeCalificarOtros)
        {
            return;
        }

        if (!FormatosOperativos.TryParseFechaIso(FechaCorteActivo, out var fechaCorte)
            || !FormatosOperativos.TryParseUuid(CuentaActivoId, out var cuentaId)
            || !FormatosOperativos.TryParseCentavos(SaldoActivoTexto, out var saldoCentavos)
            || !FormatosOperativos.TryParseEntero(DiasMoraActivoTexto, 0, 10_000, out var diasMora)
            || !FormatosOperativos.TryParseFechaIsoOpcional(FechaExigibilidadActivo, out var fechaExig)
            || !FormatosOperativos.TryParseUuidOpcional(InversionActivoId, out var invId)
            || !FormatosOperativos.TryParseUuidOpcional(DacionActivoId, out var dacionId)
            || !FormatosOperativos.TryParseCentavos(ProvisionManualTexto, out var provisionManualCentavos, permitirCero: true))
        {
            PublicarAviso(TipoNotificacion.Error, "Verifique fecha de corte, cuenta contable, saldo positivo, días de mora y identificadores opcionales.");
            return;
        }

        var solicitud = new CalificarOtroActivoSolicitud
        {
            FechaCorte = fechaCorte,
            TipoActivo = string.IsNullOrWhiteSpace(TipoActivo) ? "INVERSION" : TipoActivo,
            CuentaContableId = cuentaId.ToString("D"),
            Saldo = new Dinero { Centavos = saldoCentavos },
            DiasMora = diasMora,
            FechaExigibilidad = fechaExig,
            InversionId = invId,
            DacionId = dacionId,
            Referencia = ReferenciaActivo.Trim(),
            CategoriaCualitativa = CategoriaCualitativa.Trim(),
            Exento = ExentoActivo,
            Fundamento = FundamentoActivo.Trim(),
            TieneProvisionManual = TieneProvisionManual,
            ProvisionConstituidaManual = new Dinero { Centavos = TieneProvisionManual ? provisionManualCentavos : 0 },
        };

        await EjecutarEscrituraAsync(
            "D7.CalificarOtroActivo",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioRiesgoYProvisiones.ServicioRiesgoYProvisionesClient>()
                    .CalificarOtroActivoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Calificacion is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo calificar el activo." },
            r =>
            {
                var c = r.Calificacion!;
                Canal.Operativo.UltimoPeriodoContableId = c.PeriodoContableId;
                ResumenOtroActivo =
                    $"Activo calificado · {EtiquetaTipoActivo(c.TipoActivo)} · {EtiquetaCategoria(c.Categoria)} · " +
                    $"Requerida {FormatosOperativos.FormatearDolares(c.ProvisionRequerida?.Centavos ?? 0)} · " +
                    $"Constituida {FormatosOperativos.FormatearDolares(c.ProvisionConstituida?.Centavos ?? 0)} · " +
                    $"Candidata castigo: {(c.CandidataACastigo ? "Sí" : "No")}";
                PublicarAviso(TipoNotificacion.Exito, $"Activo calificado · {EtiquetaCategoria(c.Categoria)}.");
            },
            ct);
    }

    [RelayCommand]
    private async Task ElaborarInformeAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeInforme)
        {
            return;
        }

        if (!FormatosOperativos.TryParseFechaIso(FechaCorteInforme, out var fecha))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese la fecha de corte del informe en formato DD/MM/AAAA.");
            return;
        }

        var solicitud = new ElaborarInformeCalificacionSolicitud
        {
            FechaCorte = fecha,
            GenerarAsientoAjuste = GenerarAsientoAjuste,
            GlosaAjuste = GlosaAjusteInforme.Trim(),
        };

        await EjecutarEscrituraAsync(
            "D7.ElaborarInformeCalificacion",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioRiesgoYProvisiones.ServicioRiesgoYProvisionesClient>()
                    .ElaborarInformeCalificacionAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Informe is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo elaborar el informe de calificación." },
            r => CargarInforme(r.Informe!, "Informe de calificación elaborado."),
            ct);
    }

    [RelayCommand]
    private async Task ConsultarInformeAsync(CancellationToken ct)
    {
        var infTexto = string.IsNullOrWhiteSpace(InformeId) ? Canal.Operativo.UltimoInformeCalificacionId : InformeId;
        if (!FormatosOperativos.TryParseUuid(infTexto, out var informeId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese un identificador válido del informe de calificación.");
            return;
        }

        await EjecutarConsultaAsync(
            () => UsuarioActualId is not null && !Ocupado && PuedeInforme,
            async token =>
            {
                using var llamada = Canal.Cliente<ServicioRiesgoYProvisiones.ServicioRiesgoYProvisionesClient>()
                    .ConsultarInformeCalificacionAsync(
                        new ConsultarInformeCalificacionSolicitud { InformeCalificacionId = informeId.ToString("D") },
                        deadline: Plazo(),
                        cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Informe is not null,
            static r => r.Error,
            r => CargarInforme(r.Informe!, "Informe de calificación consultado."),
            LimpiarInforme,
            () => _renglones.Count > 0,
            "No se pudo consultar el informe de calificación.",
            ct);
    }

    [RelayCommand]
    private async Task AprobarInformeAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeInforme)
        {
            return;
        }

        var infTexto = InformeId;
        if (!FormatosOperativos.TryParseUuid(infTexto, out var informeId)
            || !FormatosOperativos.TryParseUuid(FirmadoRepresentanteId, out var repId)
            || !FormatosOperativos.TryParseUuid(ResolucionDirectivoId, out var resDirId)
            || !FormatosOperativos.TryParseUuid(ResolucionControlId, out var resCtrlId)
            || !FormatosOperativos.TryParseUuid(ArchivoInformeId, out var archivoId)
            || !FormatosOperativos.TryParseUuidOpcional(AsientoInformeId, out var asientoId))
        {
            PublicarAviso(TipoNotificacion.Error, "Complete identificador de informe, representante, resoluciones directivo/control y archivo.");
            return;
        }

        var solicitud = new AprobarInformeCalificacionSolicitud
        {
            InformeCalificacionId = informeId.ToString("D"),
            FirmadoRepresentante = repId.ToString("D"),
            ResolucionDirectivoId = resDirId.ToString("D"),
            ResolucionControlId = resCtrlId.ToString("D"),
            ArchivoId = archivoId.ToString("D"),
            Recomendaciones = RecomendacionesInforme.Trim(),
            AsientoId = asientoId,
        };

        await EjecutarEscrituraAsync(
            "D7.AprobarInformeCalificacion",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioRiesgoYProvisiones.ServicioRiesgoYProvisionesClient>()
                    .AprobarInformeCalificacionAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Informe is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo aprobar el informe de calificación." },
            r => CargarInforme(r.Informe!, "Informe de calificación aprobado."),
            ct);
    }

    [RelayCommand]
    private async Task PresentarInformeAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeInforme)
        {
            return;
        }

        var infTexto = InformeId;
        if (!FormatosOperativos.TryParseUuid(infTexto, out var informeId)
            || !FormatosOperativos.TryParseFechaIso(FechaPresentacionInforme, out var fechaPresentacion))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese identificador del informe y fecha de presentación (DD/MM/AAAA).");
            return;
        }

        var solicitud = new PresentarInformeCalificacionSolicitud
        {
            InformeCalificacionId = informeId.ToString("D"),
            FechaPresentacion = fechaPresentacion,
        };

        await EjecutarEscrituraAsync(
            "D7.PresentarInformeCalificacion",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioRiesgoYProvisiones.ServicioRiesgoYProvisionesClient>()
                    .PresentarInformeCalificacionAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Informe is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo registrar la presentación del informe." },
            r => CargarInforme(r.Informe!, "Presentación del informe registrada."),
            ct);
    }

    private void CargarInforme(InformeCalificacionContrato inf, string aviso)
    {
        Canal.Operativo.UltimoInformeCalificacionId = inf.InformeCalificacionId;
        Canal.Operativo.UltimoPeriodoContableId = inf.PeriodoContableId;
        _actualizandoInformeConsultado = true;
        try
        {
            InformeId = inf.InformeCalificacionId;
        }
        finally
        {
            _actualizandoInformeConsultado = false;
        }
        ActualizarArchivoAsociado(inf.ArchivoId);
        _renglones.Clear();
        foreach (var l in inf.Renglones)
        {
            _renglones.Add(new FilaLineaInformeRiesgoTabla(
                l.Renglon,
                EtiquetaTipoActivo(l.TipoActivo),
                EtiquetaCategoria(l.Categoria),
                l.Agrupacion,
                FormatosOperativos.FormatearDolares(l.Saldo?.Centavos ?? 0),
                FormatosOperativos.FormatearDolares(l.ProvisionRequerida?.Centavos ?? 0),
                FormatosOperativos.FormatearDolares(l.ProvisionConstituida?.Centavos ?? 0),
                FormatosOperativos.FormatearDolares(l.AjusteRequerido?.Centavos ?? 0)));
        }

        PaginadorRenglones.RefrescarFuente(_renglones);
        ResumenInforme =
            $"Informe consultado · {EtiquetaEstadoInforme(inf.Estado)} · Corte {FechaVisible.Formatear(inf.FechaCorte)} · " +
            $"Total ajuste requerido {FormatosOperativos.FormatearDolares(inf.TotalAjusteRequerido?.Centavos ?? 0)}" +
            (string.IsNullOrWhiteSpace(inf.FechaPresentacion) ? string.Empty : $" · Presentado {FechaVisible.Formatear(inf.FechaPresentacion)}");
        PublicarAviso(TipoNotificacion.Exito, aviso);
    }

    private static string EtiquetaEstadoInforme(string estado) => estado.Trim().ToUpperInvariant() switch
    {
        "BORRADOR" => "Borrador",
        "ELABORADO" => "Elaborado",
        "APROBADO" => "Aprobado",
        "PRESENTADO" => "Presentado",
        "OBSERVADO" => "Observado",
        _ => "Registrado",
    };

    public static string EtiquetaTipoActivo(string tipo) => tipo.Trim().ToUpperInvariant() switch
    {
        "INVERSION" => "Inversión",
        "CUENTA_POR_COBRAR" => "Cuenta por cobrar",
        "DACION_PAGO" => "Dación en pago",
        "OTRO" => "Otro activo",
        _ => "Otro activo",
    };

    private static string EtiquetaCategoria(string categoria) => categoria.Trim().ToUpperInvariant() switch
    {
        "A" or "B" or "C" or "D" or "E" => $"Categoría {categoria.Trim().ToUpperInvariant()}",
        _ => "Sin categoría",
    };

    private void LimpiarInforme()
    {
        ActualizarArchivoAsociado(string.Empty);
        AsientoInformeId = RecomendacionesInforme = FechaPresentacionInforme = string.Empty;
        FirmadoRepresentanteId = ResolucionDirectivoId = ResolucionControlId = string.Empty;
        RepresentanteFirmanteSeleccionado = UsuariosDisponibles.FirstOrDefault();
        ResolucionDirectivoSeleccionada = ResolucionesDisponibles.FirstOrDefault();
        ResolucionControlSeleccionada = ResolucionesDisponibles.FirstOrDefault();
        _renglones.Clear();
        ResumenInforme = string.Empty;
        PaginadorRenglones.RefrescarFuente(_renglones);
    }

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        CancelarConsultaActiva(ConsultarInformeCommand);
        CancelarConsultaInformes();
    }

    protected override void AlLiberar()
    {
        CancelarConsultaActiva(ConsultarInformeCommand);
        CancelarConsultaInformes();
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        FechaCorteCartera = GlosaCartera = ResumenCartera = FechaCorteActivo = CuentaActivoId =
            SaldoActivoTexto = FechaExigibilidadActivo = InversionActivoId = DacionActivoId = ReferenciaActivo =
            CategoriaCualitativa = FundamentoActivo = ResumenOtroActivo = FechaCorteInforme = GlosaAjusteInforme =
            InformeId = FirmadoRepresentanteId = ResolucionDirectivoId = ResolucionControlId = ArchivoInformeId =
            AsientoInformeId = RecomendacionesInforme = FechaPresentacionInforme = string.Empty;
        TipoActivo = "INVERSION";
        DiasMoraActivoTexto = "0";
        ProvisionManualTexto = "0.00";
        ExentoActivo = TieneProvisionManual = GenerarAsientoAjuste = false;
        CuentaActivoSeleccionada = CuentasContablesDisponibles.FirstOrDefault();
        RepresentanteFirmanteSeleccionado = UsuariosDisponibles.FirstOrDefault();
        ResolucionDirectivoSeleccionada = ResolucionesDisponibles.FirstOrDefault();
        ResolucionControlSeleccionada = ResolucionesDisponibles.FirstOrDefault();
        _categorias.Clear();
        PaginadorCategorias.RefrescarFuente(_categorias);
        LimpiarInforme();
        BusquedaInformes = string.Empty;
        EstadoInformeFiltro = EstadosInformes[0];
        InvalidarListadoInformes();
    }
}
