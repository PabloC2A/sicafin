using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.OperacionTecnica;
using SICAFIN.Contratos.ProcesosProgramados;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Procesos programados institucionales y migración controlada de base exclusivos para administración.</summary>
public abstract partial class PantallaOperacionTecnicaViewModel : PantallaOperativaViewModel
{
    /// <summary>Inicializa la pantalla y el detalle de sellos asociado a la selección.</summary>
    protected PantallaOperacionTecnicaViewModel(CanalServicio canal) : base(canal)
    {
        TablaSellos = CrearTablaSellos();
    }

    /// <summary>Título visible de la pantalla en el encabezado y la navegación.</summary>
    public virtual string Titulo => "Operación técnica y procesos";

    /// <summary>Módulo funcional asociado a la pantalla.</summary>
    public virtual string Modulo => "Sistema";

    /// <summary>Permisos requeridos por la pantalla.</summary>
    public virtual IReadOnlyList<string> Permisos { get; } =
    [
        CatalogoPermisos.SellarBitacora,
        CatalogoPermisos.MarcarCuentasInactivas,
        CatalogoPermisos.ReclasificarGrupoDeLaCaja,
        CatalogoPermisos.EvaluarReglasDeCumplimiento,
        CatalogoPermisos.DevengarInteresDiario,
        CatalogoPermisos.CapitalizarIntereses,
        CatalogoPermisos.GenerarMoraYDebitarCuotasVencidas,
        CatalogoPermisos.ActualizarVersionYMigrarLaBase,
    ];

    private ServicioProcesosProgramados.ServicioProcesosProgramadosClient ClienteProcesos =>
        Canal.Cliente<ServicioProcesosProgramados.ServicioProcesosProgramadosClient>();

    private ServicioOperacionTecnica.ServicioOperacionTecnicaClient ClienteTecnica =>
        Canal.Cliente<ServicioOperacionTecnica.ServicioOperacionTecnicaClient>();

    public IReadOnlyList<OpcionOperacionTecnica> MomentosCumplimiento { get; } =
    [
        new("TRANSACCION", "Transacción"),
        new("CIERRE_DIARIO", "Cierre diario"),
        new("CIERRE_MENSUAL", "Cierre mensual"),
    ];

    public sealed record OpcionOperacionTecnica(string Codigo, string Etiqueta);

    public OpcionOperacionTecnica? MomentoCumplimientoSeleccionado
    {
        get => MomentosCumplimiento.FirstOrDefault(opcion => opcion.Codigo == ReglasMomento);
        set
        {
            if (value is not null)
            {
                ReglasMomento = value.Codigo;
            }
        }
    }

    public TablaTextoViewModel TablaSellos { get; }
    public TablaTextoViewModel TablaEvaluaciones { get; } = new("REGLA", "MEDIDO", "LÍMITE", "RESULTADO", "ALERTA");
    public TablaTextoViewModel TablaEjecucionesFinancieras { get; } = new("PROCESO", "FECHA / CORTE", "RESUMEN", "DETALLE", "");
    public TablaTextoViewModel TablaEjecucionesCumplimiento { get; } = new("PROCESO", "FECHA CORTE", "RESULTADO", "DETALLE", "");
    public TablaTextoViewModel TablaEjecucionesMigracion { get; } = new("VERSIÓN ANTERIOR", "VERSIÓN APLICADA", "MIGRACIÓN", "BITÁCORA ÍNTEGRA", "");

    private readonly List<FilaTexto> _ejecucionesFinancieras = [];
    private readonly List<FilaTexto> _ejecucionesCumplimiento = [];
    private readonly List<FilaTexto> _ejecucionesMigracion = [];

    [ObservableProperty] public partial string CantidadProcesosFinancierosVisible { get; private set; } = "0";
    [ObservableProperty] public partial string UltimoProcesoFinancieroVisible { get; private set; } = "Sin ejecuciones";

    private bool _suprimirAvisoConsultaSellos;

    [ObservableProperty] public partial bool PuedeSellarBitacora { get; private set; }
    [ObservableProperty] public partial bool PuedeMarcarInactivas { get; private set; }
    [ObservableProperty] public partial bool PuedeReclasificarGrupo { get; private set; }
    [ObservableProperty] public partial bool PuedeEvaluarReglas { get; private set; }
    [ObservableProperty] public partial bool PuedeDevengarInteres { get; private set; }
    [ObservableProperty] public partial bool PuedeCapitalizarIntereses { get; private set; }
    [ObservableProperty] public partial bool PuedeGenerarMora { get; private set; }
    [ObservableProperty] public partial bool PuedeMigrarBase { get; private set; }

    // Tab 0: Bitácora
    [ObservableProperty] public partial string FiltroFechaSellos { get; set; } = string.Empty;
    [ObservableProperty] public partial string SelloFecha { get; set; } = string.Empty;
    [ObservableProperty] public partial string SelloEventoDesdeTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string SelloEventoHastaTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenSello { get; private set; } = string.Empty;
    [ObservableProperty] public partial string HashSelloSeleccionado { get; private set; } = string.Empty;
    [ObservableProperty] public partial string? ErrorConsultaSellos { get; private set; }
    [ObservableProperty] public partial string CantidadSellosVisible { get; private set; } = "—";
    [ObservableProperty] public partial string RangoFechasSellosVisible { get; private set; } = "Sin consulta";

    private readonly Dictionary<string, string> _hashesSellos = new(StringComparer.Ordinal);

    // Tab 1: Procesos financieros
    [ObservableProperty] public partial string DevengoFecha { get; set; } = string.Empty;
    [ObservableProperty] public partial string CapitalizacionFecha { get; set; } = string.Empty;
    [ObservableProperty] public partial string MoraFechaCorte { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenFinanciero { get; private set; } = string.Empty;

    // Tab 2: Cuentas, grupo y cumplimiento
    [ObservableProperty] public partial string InactivasFechaCorte { get; set; } = string.Empty;
    [ObservableProperty] public partial string GrupoFechaCorte { get; set; } = string.Empty;
    [ObservableProperty] public partial string ActivosTotalesTexto { get; set; } = string.Empty;
    [NotifyPropertyChangedFor(nameof(ResumenAsientoCierre))]
    [NotifyPropertyChangedFor(nameof(TieneAsientoCierre))]
    [ObservableProperty] public partial string AsientoCierreId { get; set; } = string.Empty;
    [ObservableProperty] public partial string SegmentoSfps { get; set; } = string.Empty;
    [ObservableProperty] public partial string ReglasFechaCorte { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MomentoCumplimientoSeleccionado))]
    public partial string ReglasMomento { get; set; } = "CIERRE_MENSUAL";
    [ObservableProperty] public partial string ValoresMedidosTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenCumplimiento { get; private set; } = string.Empty;

    // Tab 3: Migración de esquema
    [ObservableProperty] public partial string VersionObjetivoTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenMigracion { get; private set; } = string.Empty;

    /// <inheritdoc />
    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        EstablecerAutorizacion(
            sesion.TieneCapacidad(CatalogoPermisos.SellarBitacora),
            sesion.TieneCapacidad(CatalogoPermisos.MarcarCuentasInactivas),
            sesion.TieneCapacidad(CatalogoPermisos.ReclasificarGrupoDeLaCaja),
            sesion.TieneCapacidad(CatalogoPermisos.EvaluarReglasDeCumplimiento),
            sesion.TieneCapacidad(CatalogoPermisos.DevengarInteresDiario),
            sesion.TieneCapacidad(CatalogoPermisos.CapitalizarIntereses),
            sesion.TieneCapacidad(CatalogoPermisos.GenerarMoraYDebitarCuotasVencidas),
            sesion.TieneCapacidad(CatalogoPermisos.ActualizarVersionYMigrarLaBase));
    }

    private void ConfirmarConContexto<TContexto>(
        Func<TContexto> leerContexto,
        string titulo,
        string resumen,
        string accion,
        Func<CancellationToken, Task> ejecutar)
    {
        var contexto = leerContexto();
        var version = VersionSesion;
        Confirmar(titulo, resumen, accion, ct =>
        {
            if (UsuarioActualId is null || VersionSesion != version || !PuedeEscribir
                || !EqualityComparer<TContexto>.Default.Equals(contexto, leerContexto()))
            {
                AvisarError("Los datos o permisos cambiaron. Revise el proceso y confirme nuevamente.");
                return Task.CompletedTask;
            }

            return ejecutar(ct);
        });
    }

    partial void OnFiltroFechaSellosChanged(string value)
    {
        ErrorConsultaSellos = null;
        CancelarConsultaActiva(ConsultarSellosCommand);
        LimpiarResultadoSellos();
        RangoFechasSellosVisible = string.IsNullOrWhiteSpace(value) ? "Sin consulta" : "Filtro pendiente";
    }

    private void LimpiarResultadoSellos()
    {
        TablaSellos.Limpiar();
        _hashesSellos.Clear();
        HashSelloSeleccionado = string.Empty;
        CantidadSellosVisible = "—";
        RangoFechasSellosVisible = "Sin consulta";
    }

    private TablaTextoViewModel CrearTablaSellos()
    {
        var tabla = new TablaTextoViewModel("FECHA", "RANGO EVENTOS", "CANTIDAD", "", "");
        tabla.FilaSeleccionada += fila => HashSelloSeleccionado =
            fila.Id is not null && _hashesSellos.TryGetValue(fila.Id, out var hash) ? hash : string.Empty;
        return tabla;
    }

    internal void EstablecerAutorizacion(
        bool sellarBitacora,
        bool marcarInactivas,
        bool reclasificarGrupo,
        bool evaluarReglas,
        bool devengarInteres,
        bool capitalizarIntereses,
        bool generarMora,
        bool migrarBase)
    {
        PuedeSellarBitacora = sellarBitacora;
        PuedeMarcarInactivas = marcarInactivas;
        PuedeReclasificarGrupo = reclasificarGrupo;
        PuedeEvaluarReglas = evaluarReglas;
        PuedeDevengarInteres = devengarInteres;
        PuedeCapitalizarIntereses = capitalizarIntereses;
        PuedeGenerarMora = generarMora;
        PuedeMigrarBase = migrarBase;
    }

    [RelayCommand]
    private void PrecargarDesdeSesion() =>
        AsientoCierreId = Canal.Operativo.UltimoAsientoId ?? string.Empty;

    [RelayCommand]
    private void QuitarAsientoCierre() => AsientoCierreId = string.Empty;

    [RelayCommand]
    private Task ConsultarSellosAsync(CancellationToken ct) =>
        ConsultarSellosInternoAsync(!_suprimirAvisoConsultaSellos, ct);

    protected async Task ConsultarSellosSilenciosoAsync(CancellationToken ct)
    {
        if (!PuedeSellarBitacora)
        {
            return;
        }

        _suprimirAvisoConsultaSellos = true;
        try
        {
            await ConsultarSellosInternoAsync(anunciarExito: false, ct);
        }
        finally
        {
            _suprimirAvisoConsultaSellos = false;
        }
    }

    [RelayCommand]
    private void LimpiarFiltroSellos()
    {
        FiltroFechaSellos = string.Empty;
        if (PuedeSellarBitacora && ConsultarSellosCommand.CanExecute(null))
        {
            ConsultarSellosCommand.Execute(null);
        }
    }

    private Task ConsultarSellosInternoAsync(bool anunciarExito, CancellationToken ct)
    {
        if (!PuedeSellarBitacora)
        {
            LimpiarResultadoSellos();
            AvisarError("Su usuario no tiene permiso para consultar los sellos de bitácora.");
            return Task.CompletedTask;
        }

        if (!FormatosOperativos.TryParseFechaIsoOpcional(FiltroFechaSellos, out var fecha))
        {
            AvisarError("La fecha de filtro debe usar formato DD/MM/AAAA.");
            return Task.CompletedTask;
        }

        ErrorConsultaSellos = null;
        return LeerAsync(
            token => ClienteProcesos.ConsultarSellosBitacoraAsync(
                new ConsultarSellosBitacoraSolicitud { Fecha = fecha },
                deadline: Plazo(),
                cancellationToken: token),
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                LimpiarResultadoSellos();
                foreach (var sello in r.Sellos)
                {
                    _hashesSellos[sello.SelloId] = sello.HashRaiz;
                }
                CantidadSellosVisible = r.Sellos.Count.ToString(CultureInfo.InvariantCulture);
                var fechas = r.Sellos.Select(s => s.Fecha).Where(f => !string.IsNullOrWhiteSpace(f)).Order(StringComparer.Ordinal).ToArray();
                RangoFechasSellosVisible = fechas.Length switch
                {
                    0 => "Sin fechas disponibles",
                    1 => FechaVisible.Formatear(fechas[0]),
                    _ => $"{FechaVisible.Formatear(fechas[0])} – {FechaVisible.Formatear(fechas[^1])}",
                };
                TablaSellos.Cargar(r.Sellos.Select(s => new FilaTexto(
                    FechaVisible.Formatear(s.Fecha),
                    $"{s.EventoDesde}..{s.EventoHasta}",
                    s.CantidadEventos.ToString(CultureInfo.InvariantCulture),
                    string.Empty,
                    string.Empty,
                    s.SelloId)));
                if (anunciarExito)
                {
                    AvisarExito($"Se encontraron {r.Sellos.Count} sello(s) de bitácora.");
                }
            },
            "No se pudieron consultar los sellos de bitácora.",
            ct,
            LimpiarResultadoSellos,
            limpiarAnteCualquierFallo: true,
            mostrarErrorEnVista: aviso => ErrorConsultaSellos = aviso);
    }

    [RelayCommand]
    private void VerDetalleSello(FilaTexto? fila)
    {
        if (PuedeSellarBitacora && fila is not null && TablaSellos.Paginador.Elementos.Contains(fila))
        {
            TablaSellos.Seleccionada = fila;
        }
    }

    [RelayCommand]
    private void SolicitarSellado()
    {
        if (!PuedeEscribir || !PuedeSellarBitacora)
        {
            return;
        }

        if (!FormatosOperativos.TryParseFechaIsoOpcional(SelloFecha, out var fecha)
            || !FormatosOperativos.TryParseUuidOpcional(PoliticaSelloSeleccionada?.PoliticaId, out var politica))
        {
            AvisarError("Verifique fecha (DD/MM/AAAA) y selección opcional de política de retención.");
            return;
        }

        var solicitud = new SellarBitacoraSolicitud
        {
            Fecha = fecha,
            PoliticaRetencionId = politica,
        };
        var tieneDesde = !string.IsNullOrWhiteSpace(SelloEventoDesdeTexto);
        var tieneHasta = !string.IsNullOrWhiteSpace(SelloEventoHastaTexto);
        if (tieneDesde != tieneHasta)
        {
            AvisarError("Si especifica un rango de eventos debe indicar tanto evento desde como evento hasta.");
            return;
        }

        if (tieneDesde)
        {
            if (!FormatosOperativos.TryParseEnteroLargo(SelloEventoDesdeTexto, 1, long.MaxValue, out var desde)
                || !FormatosOperativos.TryParseEnteroLargo(SelloEventoHastaTexto, desde, long.MaxValue, out var hasta))
            {
                AvisarError("El rango de eventos debe usar enteros positivos con fin mayor o igual que el inicio.");
                return;
            }

            solicitud.EventoDesde = desde;
            solicitud.EventoHasta = hasta;
        }

        ConfirmarConContexto(
            () => (PuedeSellarBitacora, SelloFecha, SelloEventoDesdeTexto, SelloEventoHastaTexto, PoliticaSelloSeleccionada?.PoliticaId),
            "Sellar bitácora criptográfica",
            $"Se emitirá un sello criptográfico sobre la bitácora{(string.IsNullOrEmpty(fecha) ? string.Empty : $" para la fecha {FechaVisible.Formatear(fecha)}")}.",
            "Emitir sello",
            async ct =>
            {
                var selladoExitoso = false;
                await EscribirAsync(
                    "D15.SellarBitacora",
                    (id, token) =>
                    {
                        solicitud.ComandoId = id;
                        return ClienteProcesos.SellarBitacoraAsync(solicitud, deadline: Plazo(30), cancellationToken: token);
                    },
                    static r => r.Exito && r.Sello is not null ? null : ErrorPorDefecto(r.Error, "No se pudo sellar la bitácora."),
                    r =>
                    {
                        selladoExitoso = true;
                        ResumenSello = $"Sello emitido · Eventos {r.Sello.EventoDesde}..{r.Sello.EventoHasta} ({r.Sello.CantidadEventos}) · Hash {r.Sello.HashRaiz}.";
                        CerrarFormularioFlotanteAlExito();
                        AvisarExito("Sello de bitácora generado.");
                    },
                    ct);
                if (selladoExitoso && PuedeSellarBitacora && !ct.IsCancellationRequested)
                {
                    await ConsultarSellosSilenciosoAsync(ct);
                }
            });
    }

    [RelayCommand]
    private void SolicitarDevengo()
    {
        if (!PuedeEscribir || !PuedeDevengarInteres)
        {
            return;
        }

        if (!FormatosOperativos.TryParseFechaIso(DevengoFecha, out var fecha))
        {
            AvisarError("Ingrese la fecha del devengo diario (DD/MM/AAAA).");
            return;
        }

        var solicitud = new DevengarInteresDiarioSolicitud { Fecha = fecha };
        ConfirmarConContexto(
            () => (PuedeDevengarInteres, DevengoFecha),
            "Devengar interés diario de ahorro",
            $"Se calcularán y registrarán los devengos diarios de ahorro para {FechaVisible.Formatear(fecha)}.",
            "Ejecutar devengo",
            ct => EscribirAsync(
                "D15.DevengarInteresDiario",
                (id, token) =>
                {
                    solicitud.ComandoId = id;
                    return ClienteProcesos.DevengarInteresDiarioAsync(solicitud, deadline: Plazo(30), cancellationToken: token);
                },
                static r => r.Exito && r.Resultado is not null ? null : ErrorPorDefecto(r.Error, "No se pudo ejecutar el devengo diario."),
                r =>
                {
                    var d = r.Resultado;
                    ResumenFinanciero = $"Devengo {FechaVisible.Formatear(d.Fecha)}: evaluadas {d.CuentasEvaluadas}, registradas {d.DevengosRegistrados}, omitidas {d.DevengosOmitidosYaExistentes}.";
                    RegistrarEjecucionFinanciera("Devengo diario", FechaVisible.Formatear(d.Fecha),
                        $"{d.DevengosRegistrados} registrada(s)",
                        $"Evaluadas: {d.CuentasEvaluadas} · Omitidas: {d.DevengosOmitidosYaExistentes}");
                    AvisarExito("Devengo diario completado.");
                },
                ct));
    }

    [RelayCommand]
    private void SolicitarCapitalizacion()
    {
        if (!PuedeEscribir || !PuedeCapitalizarIntereses)
        {
            return;
        }

        if (!FormatosOperativos.TryParseFechaIso(CapitalizacionFecha, out var fecha))
        {
            AvisarError("Ingrese la fecha de cierre de mes (DD/MM/AAAA).");
            return;
        }

        var solicitud = new CapitalizarInteresesSolicitud { FechaCierreMes = fecha };
        ConfirmarConContexto(
            () => (PuedeCapitalizarIntereses, CapitalizacionFecha),
            "Capitalizar intereses de ahorro",
            $"Se capitalizarán los intereses acumulados hasta el cierre {FechaVisible.Formatear(fecha)}.",
            "Capitalizar intereses",
            ct => EscribirAsync(
                "D15.CapitalizarIntereses",
                (id, token) =>
                {
                    solicitud.ComandoId = id;
                    return ClienteProcesos.CapitalizarInteresesAsync(solicitud, deadline: Plazo(30), cancellationToken: token);
                },
                static r => r.Exito && r.Resultado is not null ? null : ErrorPorDefecto(r.Error, "No se pudo capitalizar intereses."),
                r =>
                {
                    var d = r.Resultado;
                    ResumenFinanciero = $"Capitalización {d.Periodo} ({FechaVisible.Formatear(d.FechaCierreMes)}): {d.CuentasCapitalizadas} cuenta(s) · Total {FormatosOperativos.FormatearDolares(d.TotalInteresCapitalizadoCentavos)} · Alertas RESU: {d.AlertasResuGeneradas}.";
                    RegistrarEjecucionFinanciera("Capitalización mensual", FechaVisible.Formatear(d.FechaCierreMes),
                        $"{d.CuentasCapitalizadas} cuenta(s)",
                        $"Período {d.Periodo} · Total {FormatosOperativos.FormatearDolares(d.TotalInteresCapitalizadoCentavos)} · Alertas RESU: {d.AlertasResuGeneradas}");
                    AvisarExito("Capitalización mensual completada.");
                },
                ct));
    }

    [RelayCommand]
    private void SolicitarMoraYDebito()
    {
        if (!PuedeEscribir || !PuedeGenerarMora)
        {
            return;
        }

        if (!FormatosOperativos.TryParseFechaIso(MoraFechaCorte, out var fecha))
        {
            AvisarError("Verifique la fecha de corte (DD/MM/AAAA).");
            return;
        }

        var solicitud = new GenerarMoraYDebitarCuotasSolicitud { FechaCorte = fecha };

        ConfirmarConContexto(
            () => (PuedeGenerarMora, MoraFechaCorte),
            "Generar mora y debitar cuotas vencidas",
            $"Se procesarán las cuotas vencidas al {FechaVisible.Formatear(fecha)} sin autorizar débitos.",
            "Procesar mora",
            ct => EscribirAsync(
                "D15.GenerarMoraYDebitarCuotasVencidas",
                (id, token) =>
                {
                    solicitud.ComandoId = id;
                    return ClienteProcesos.GenerarMoraYDebitarCuotasAsync(solicitud, deadline: Plazo(30), cancellationToken: token);
                },
                static r => r.Exito && r.Resultado is not null ? null : ErrorPorDefecto(r.Error, "No se pudo procesar mora y débitos."),
                r =>
                {
                    var d = r.Resultado;
                    ResumenFinanciero = $"Corte {FechaVisible.Formatear(d.FechaCorte)}: {d.CuotasVencidasProcesadas} vencida(s), mora delta {FormatosOperativos.FormatearDolares(d.MoraGeneradaDeltaCentavos)}, {d.CuotasDebitadas} debitada(s) ({FormatosOperativos.FormatearDolares(d.TotalDebitadoCentavos)}).";
                    RegistrarEjecucionFinanciera("Mora y débitos", FechaVisible.Formatear(d.FechaCorte),
                        $"{d.CuotasVencidasProcesadas} vencida(s)",
                        $"Mora {FormatosOperativos.FormatearDolares(d.MoraGeneradaDeltaCentavos)} · Debitadas: {d.CuotasDebitadas} ({FormatosOperativos.FormatearDolares(d.TotalDebitadoCentavos)})");
                    CerrarFormularioFlotanteAlExito();
                    AvisarExito("Proceso de mora y débito automático ejecutado.");
                },
                ct));
    }

    [RelayCommand]
    private void SolicitarCuentasInactivas()
    {
        if (!PuedeEscribir || !PuedeMarcarInactivas)
        {
            return;
        }

        if (!FormatosOperativos.TryParseFechaIso(InactivasFechaCorte, out var fecha))
        {
            AvisarError("Ingrese la fecha de corte (DD/MM/AAAA) para marcar cuentas inactivas.");
            return;
        }

        var solicitud = new MarcarCuentasInactivasSolicitud { FechaCorte = fecha };
        ConfirmarConContexto(
            () => (PuedeMarcarInactivas, InactivasFechaCorte),
            "Marcar cuentas de ahorro inactivas",
            $"Se evaluarán cuentas de ahorro sin movimiento al corte {FechaVisible.Formatear(fecha)}.",
            "Marcar inactivas",
            ct => EscribirAsync(
                "D15.MarcarCuentasInactivas",
                (id, token) =>
                {
                    solicitud.ComandoId = id;
                    return ClienteProcesos.MarcarCuentasInactivasAsync(solicitud, deadline: Plazo(30), cancellationToken: token);
                },
                static r => r.Exito && r.Resultado is not null ? null : ErrorPorDefecto(r.Error, "No se pudo ejecutar el marcado de inactivas."),
                r =>
                {
                    var d = r.Resultado;
                    ResumenCumplimiento = $"Corte {FechaVisible.Formatear(d.FechaCorte)} (umbral {d.MesesInactividadVigentes} meses): {d.CuentasEvaluadas} evaluadas, {d.CuentasInactivadas} inactivadas.";
                    RegistrarEjecucionCumplimiento("Cuentas inactivas", FechaVisible.Formatear(d.FechaCorte),
                        $"{d.CuentasInactivadas} inactivada(s)",
                        $"Evaluadas: {d.CuentasEvaluadas} · Umbral {d.MesesInactividadVigentes} meses");
                    CerrarFormularioFlotanteAlExito();
                    AvisarExito("Evaluación de cuentas inactivas completada.");
                },
                ct));
    }

    [RelayCommand]
    private void SolicitarReclasificacionGrupo()
    {
        if (!PuedeEscribir || !PuedeReclasificarGrupo)
        {
            return;
        }

        if (!FormatosOperativos.TryParseFechaIso(GrupoFechaCorte, out var fecha)
            || !FormatosOperativos.TryParseUuidOpcional(AsientoCierreId, out var asiento))
        {
            AvisarError("Verifique fecha de corte (DD/MM/AAAA) y identificador opcional del asiento de cierre.");
            return;
        }

        var solicitud = new ReclasificarGrupoDeLaCajaSolicitud
        {
            FechaCorte = fecha,
            AsientoCierreId = asiento,
            SegmentoSfps = SegmentoSfps.Trim(),
        };
        if (!string.IsNullOrWhiteSpace(ActivosTotalesTexto))
        {
            if (!FormatosOperativos.TryParseCentavos(ActivosTotalesTexto, out var activos, permitirCero: true))
            {
                AvisarError("Los activos totales deben ser un monto válido en dólares.");
                return;
            }

            solicitud.ActivosTotalesCentavos = activos;
        }

        ConfirmarConContexto(
            () => (PuedeReclasificarGrupo, GrupoFechaCorte, ActivosTotalesTexto, AsientoCierreId, SegmentoSfps),
            "Reclasificar grupo normativo de la caja",
            $"Se evaluará la reclasificación del grupo y el tope de activos vigente al {FechaVisible.Formatear(fecha)}.",
            "Reclasificar grupo",
            ct => EscribirAsync(
                "D15.ReclasificarGrupoDeLaCaja",
                (id, token) =>
                {
                    solicitud.ComandoId = id;
                    return ClienteProcesos.ReclasificarGrupoDeLaCajaAsync(solicitud, deadline: Plazo(30), cancellationToken: token);
                },
                static r => r.Exito && r.Resultado is not null ? null : ErrorPorDefecto(r.Error, "No se pudo reclasificar el grupo."),
                r =>
                {
                    var d = r.Resultado;
                    ResumenCumplimiento = $"Grupo {d.CodigoGrupo} · Activos {FormatosOperativos.FormatearDolares(d.ActivosTotalesCentavos)} / Tope {FormatosOperativos.FormatearDolares(d.TopeActivosVigenteCentavos)} · {(d.SuperaTopeActivos ? d.MensajeAlerta : "Dentro de tope.")}";
                    RegistrarEjecucionCumplimiento("Reclasificación de grupo", FechaVisible.Formatear(d.FechaCorte),
                        $"Grupo {d.CodigoGrupo}",
                        $"Activos {FormatosOperativos.FormatearDolares(d.ActivosTotalesCentavos)} / Tope {FormatosOperativos.FormatearDolares(d.TopeActivosVigenteCentavos)}");
                    CerrarFormularioFlotanteAlExito();
                    AvisarExito("Reclasificación normativa evaluada.");
                },
                ct));
    }

    [RelayCommand]
    private void SolicitarEvaluacionReglas()
    {
        if (!PuedeEscribir || !PuedeEvaluarReglas)
        {
            return;
        }

        if (!FormatosOperativos.TryParseFechaIso(ReglasFechaCorte, out var fecha)
            || !FormatosOperativos.TryParseUuidOpcional(ResponsableSeleccionado?.UsuarioId, out var responsable)
            || !TryParsearValoresMedidos(ValoresMedidosTexto, out var valores))
        {
            AvisarError("Verifique fecha de corte (DD/MM/AAAA), selección opcional de responsable y valores medidos (codigo=entero).");
            return;
        }

        var solicitud = new EvaluarReglasDeCumplimientoSolicitud
        {
            FechaCorte = fecha,
            Momento = ReglasMomento,
            ResponsableAlertaId = responsable,
        };
        foreach (var par in valores)
        {
            solicitud.ValoresMedidos.Add(par.Key, par.Value);
        }

        ConfirmarConContexto(
            () => (PuedeEvaluarReglas, ReglasFechaCorte, ReglasMomento, ResponsableSeleccionado?.UsuarioId, ValoresMedidosTexto),
            "Evaluar reglas de cumplimiento",
            $"Se evaluarán las reglas activas para momento {MomentoCumplimientoSeleccionado?.Etiqueta ?? "seleccionado"} al corte {FechaVisible.Formatear(fecha)}.",
            "Evaluar reglas",
            ct => EscribirAsync(
                "D15.EvaluarReglasDeCumplimiento",
                (id, token) =>
                {
                    solicitud.ComandoId = id;
                    return ClienteProcesos.EvaluarReglasDeCumplimientoAsync(solicitud, deadline: Plazo(30), cancellationToken: token);
                },
                static r => r.Exito && r.Resultado is not null ? null : ErrorPorDefecto(r.Error, "No se pudieron evaluar las reglas de cumplimiento."),
                r =>
                {
                    var d = r.Resultado;
                    TablaEvaluaciones.Cargar(d.Detalle.Select(x => new FilaTexto(
                        x.CodigoRegla,
                        x.ValorMedido.ToString(CultureInfo.InvariantCulture),
                        x.ValorLimite.ToString(CultureInfo.InvariantCulture),
                        x.Resultado,
                        string.IsNullOrWhiteSpace(x.AlertaCumplimientoId) ? "Sin alerta" : "Alerta generada",
                        x.EvaluacionId)));
                    ResumenCumplimiento = $"Evaluadas {d.ReglasEvaluadas}: {d.ReglasCumplidas} cumplidas, {d.ReglasIncumplidas} incumplidas, {d.AlertasGeneradas} alerta(s) generada(s).";
                    RegistrarEjecucionCumplimiento("Evaluación de reglas", FechaVisible.Formatear(d.FechaCorte),
                        $"{d.ReglasCumplidas} cumplidas / {d.ReglasIncumplidas} incumplidas",
                        $"Evaluadas: {d.ReglasEvaluadas} · Alertas: {d.AlertasGeneradas}");
                    CerrarFormularioFlotanteAlExito();
                    AvisarExito("Evaluación de reglas de cumplimiento completada.");
                },
                ct));
    }

    [RelayCommand]
    private void SolicitarMigracion()
    {
        if (!PuedeEscribir || !PuedeMigrarBase)
        {
            return;
        }

        if (!FormatosOperativos.TryParseEntero(VersionObjetivoTexto, 1, 1000, out var version))
        {
            AvisarError("Ingrese la versión objetivo de esquema SQLite como entero positivo (1-1000).");
            return;
        }

        var solicitud = new ActualizarVersionYMigrarBaseSolicitud { VersionObjetivo = version };
        ConfirmarConContexto(
            () => (PuedeMigrarBase, VersionObjetivoTexto),
            "Actualizar versión y migrar base de datos",
            $"Se migrará la base hacia la versión de esquema {version}. Asegúrese de haber generado un respaldo cifrado previo.",
            "Ejecutar migración",
            ct => EscribirAsync(
                "D16.ActualizarVersionYMigrarBase",
                (id, token) =>
                {
                    solicitud.ComandoId = id;
                    return ClienteTecnica.ActualizarVersionYMigrarBaseAsync(solicitud, deadline: Plazo(60), cancellationToken: token);
                },
                static r => r.Exito ? null : ErrorPorDefecto(r.Error, "No se pudo migrar la base de datos."),
                r =>
                {
                    ResumenMigracion = $"Versión {r.VersionAnterior} → {r.VersionAplicada} · Migración ejecutada: {(r.MigracionEjecutada ? "Sí" : "No")} · Bitácora íntegra: {(r.CadenaBitacoraIntegra ? "Sí" : "No")}.";
                    _ejecucionesMigracion.Insert(0, new FilaTexto(
                        $"v{r.VersionAnterior}",
                        $"v{r.VersionAplicada}",
                        r.MigracionEjecutada ? "Ejecutada" : "Sin cambios",
                        r.CadenaBitacoraIntegra ? "Íntegra" : "Revisar",
                        string.Empty));
                    TablaEjecucionesMigracion.Cargar(_ejecucionesMigracion);
                    AvisarExito("Verificación y migración de esquema completadas.");
                },
                ct));
    }

    private static bool TryParsearValoresMedidos(string texto, out Dictionary<string, long> mapa)
    {
        mapa = new Dictionary<string, long>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(texto))
        {
            return true;
        }

        foreach (var linea in texto.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var partes = linea.Split('=', 2, StringSplitOptions.TrimEntries);
            if (partes.Length != 2
                || string.IsNullOrWhiteSpace(partes[0])
                || !FormatosOperativos.TryParseEnteroLargo(partes[1], long.MinValue + 1, long.MaxValue, out var val))
            {
                return false;
            }

            mapa[partes[0]] = val;
        }

        return true;
    }

    protected override void AlCambiarUsuario()
    {
        ResponsablesDisponibles = [new(string.Empty, "Sin responsable asignado")];
        var politicaElegida = PoliticaSelloSeleccionada?.PoliticaId ?? string.Empty;
        PoliticasSello = [new(string.Empty, "Usar la política de bitácora predeterminada"), .. CatalogoPoliticasRetencion.Predeterminadas];
        base.AlCambiarUsuario();
        PuedeSellarBitacora = PuedeMarcarInactivas = PuedeReclasificarGrupo = PuedeEvaluarReglas =
            PuedeDevengarInteres = PuedeCapitalizarIntereses = PuedeGenerarMora = PuedeMigrarBase = false;
        CancelarConsultaActiva(ConsultarSellosCommand);
    }

    protected override void AlLiberar()
    {
        CancelarConsultaActiva(ConsultarSellosCommand);
        base.AlLiberar();
    }

    private void RegistrarEjecucionFinanciera(string proceso, string fecha, string resumen, string detalle)
    {
        _ejecucionesFinancieras.Insert(0, new FilaTexto(proceso, fecha, resumen, detalle, string.Empty));
        TablaEjecucionesFinancieras.Cargar(_ejecucionesFinancieras);
        CantidadProcesosFinancierosVisible = _ejecucionesFinancieras.Count.ToString(CultureInfo.InvariantCulture);
        UltimoProcesoFinancieroVisible = proceso;
    }

    private void RegistrarEjecucionCumplimiento(string proceso, string fechaCorte, string resultado, string detalle)
    {
        _ejecucionesCumplimiento.Insert(0, new FilaTexto(proceso, fechaCorte, resultado, detalle, string.Empty));
        TablaEjecucionesCumplimiento.Cargar(_ejecucionesCumplimiento);
    }

    protected override void LimpiarFormulario()
    {
        PoliticaSelloSeleccionada = null;
        ResponsableSeleccionado = null;
        FiltroFechaSellos = SelloFecha = SelloEventoDesdeTexto = SelloEventoHastaTexto =
            ResumenSello = DevengoFecha = CapitalizacionFecha = MoraFechaCorte =
            ResumenFinanciero = InactivasFechaCorte = GrupoFechaCorte = ActivosTotalesTexto = AsientoCierreId =
            SegmentoSfps = ReglasFechaCorte = ValoresMedidosTexto = ResumenCumplimiento =
            VersionObjetivoTexto = ResumenMigracion = string.Empty;
        ReglasMomento = "CIERRE_MENSUAL";
        ErrorConsultaSellos = null;
        LimpiarResultadoSellos();
        TablaEvaluaciones.Limpiar();
        _ejecucionesFinancieras.Clear();
        _ejecucionesCumplimiento.Clear();
        _ejecucionesMigracion.Clear();
        TablaEjecucionesFinancieras.Limpiar();
        TablaEjecucionesCumplimiento.Limpiar();
        TablaEjecucionesMigracion.Limpiar();
        CantidadProcesosFinancierosVisible = "0";
        UltimoProcesoFinancieroVisible = "Sin ejecuciones";
    }

    /// <summary>Opciones disponibles para el formulario.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<OpcionUsuarioCatalogo> ResponsablesDisponibles { get; private set; } = [new(string.Empty, "Sin responsable asignado")];

    /// <summary>Opción elegida en el formulario.</summary>
    [ObservableProperty]
    public partial OpcionUsuarioCatalogo? ResponsableSeleccionado { get; set; }

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        await Task.WhenAll(CargarResponsablesAlertaAsync(ct), CargarPoliticasSelloAsync(ct));
    }

    protected async Task CargarResponsablesAlertaAsync(CancellationToken ct)
    {
        var version = VersionSesion;
        var (usuarios, aviso) = await ConsultasRapidasCanal.ListarUsuariosActivosAsync(Canal, Plazo(), ct);
        if (ct.IsCancellationRequested || !EsSesionVigente(version))
        {
            return;
        }

        var responsableElegido = ResponsableSeleccionado?.UsuarioId ?? string.Empty;
        ResponsablesDisponibles = [new(string.Empty, "Sin responsable asignado"), .. usuarios];
        ResponsableSeleccionado = ResponsablesDisponibles.FirstOrDefault(opcion => opcion.UsuarioId == responsableElegido);
        if (!string.IsNullOrWhiteSpace(aviso))
        {
            PublicarAviso(TipoNotificacion.Advertencia, aviso);
        }
    }

    protected async Task CargarPoliticasSelloAsync(CancellationToken ct)
    {
        var version = VersionSesion;
        var politicas = await ConsultasRapidasCanal.ListarPoliticasRetencionAsync(Canal, Plazo(), ct);
        if (ct.IsCancellationRequested || !EsSesionVigente(version))
        {
            return;
        }

        var politicaElegida = PoliticaSelloSeleccionada?.PoliticaId ?? string.Empty;
        PoliticasSello = [new(string.Empty, "Usar la política de bitácora predeterminada"), .. politicas];
        PoliticaSelloSeleccionada = PoliticasSello.FirstOrDefault(opcion => opcion.PoliticaId == politicaElegida);
    }

    /// <summary>Opciones disponibles para el formulario.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<OpcionPoliticaRetencion> PoliticasSello { get; private set; } = [new(string.Empty, "Usar la política de bitácora predeterminada"), .. CatalogoPoliticasRetencion.Predeterminadas];

    /// <summary>Opción elegida en el formulario.</summary>
    [ObservableProperty]
    public partial OpcionPoliticaRetencion? PoliticaSelloSeleccionada { get; set; }

    /// <summary>Resumen de la referencia usada en la operación.</summary>
    public string ResumenAsientoCierre => string.IsNullOrWhiteSpace(AsientoCierreId)
        ? "Sin asiento de cierre vinculado."
        : "Asiento de cierre vinculado.";

    public bool TieneAsientoCierre => !string.IsNullOrWhiteSpace(AsientoCierreId);

    public bool HayAsientoEnSesion => !string.IsNullOrWhiteSpace(Canal.Operativo.UltimoAsientoId);

    [RelayCommand]
    private void AbrirModalSelloBitacora()
    {
        if (!PuedeEscribir || !PuedeSellarBitacora)
        {
            return;
        }

        AbrirModalFlotante(new FormularioSelloBitacora(this), 680);
    }
}

public sealed record FormularioSelloBitacora(PantallaOperacionTecnicaViewModel Pantalla);
