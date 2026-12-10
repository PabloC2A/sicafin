using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Reportes;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Estructura reglamentaria listada por el catálogo reglamentario.</summary>
public sealed record FilaEstructuraCatalogoTabla(
    string EstructuraId,
    string Codigo,
    string VersionManual,
    string Formato,
    string Aplicabilidad,
    string VigenteDesde,
    int CantidadCampos,
    int CantidadReglasCuadre);

/// <summary>Definición de campo preparada para configurar estructura.</summary>
public sealed record FilaCampoEstructuraEntrada(
    int Orden,
    string Nombre,
    string Dominio,
    int Longitud,
    bool Obligatorio,
    string Origen,
    string CatalogoId);

/// <summary>Regla de cuadre preparada para configurar estructura.</summary>
public sealed record FilaReglaCuadreEntrada(
    string Descripcion,
    string CuentaContableId,
    string Filtro,
    long ToleranciaCentavos,
    string ToleranciaTexto);

/// <summary>Valor reportado manual asociado a una regla al preparar estructura.</summary>
public sealed record FilaValorReglaEntrada(
    string ReglaCuadreId,
    long ValorCentavos,
    string ValorTexto);

/// <summary>Resultado de validación de cuadre devuelto al preparar una estructura.</summary>
public sealed record FilaResultadoCuadreTabla(
    string ReglaCuadreId,
    string Descripcion,
    string ValorEstructura,
    string ValorContable,
    string Diferencia,
    string Resultado);

/// <summary>Configuración, listado, preparación con archivo descargable y envío manual de estructuras.</summary>
public sealed partial class PantallaEstructurasReporteViewModel(CanalServicio canal)
    : PantallaEscrituraViewModel(canal), IPantalla
{
    private readonly List<FilaEstructuraCatalogoTabla> _estructuras = [];
    private readonly List<FilaResultadoCuadreTabla> _resultadosCuadre = [];
    private Func<string, byte[], CancellationToken, Task<bool>>? _guardarArchivo;
    private byte[]? _archivoGeneradoBytes;
    private string _archivoGeneradoNombre = string.Empty;

    /// <inheritdoc />
    public string Titulo => "Estructuras de reporte y envíos";

    /// <inheritdoc />
    public string Modulo => "Reportes";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } =
    [
        "d10.configurar_estructuras_de_reporte",
        "d10.generar_estructura_y_registrar_su_envio_manual",
    ];

    internal override string? RolRequerido => null;

    public IReadOnlyList<string> FormatosEstructura { get; } = ["XML", "TXT", "CSV", "EXCEL", "JSON"];

    public ObservableCollection<FilaCampoEstructuraEntrada> CamposEntrada { get; } = [];
    public ObservableCollection<FilaReglaCuadreEntrada> ReglasEntrada { get; } = [];
    public ObservableCollection<FilaValorReglaEntrada> ValoresReglaEntrada { get; } = [];
    public PaginadorLista<FilaEstructuraCatalogoTabla> PaginadorEstructuras { get; } = new(8);
    public PaginadorLista<FilaResultadoCuadreTabla> PaginadorCuadres { get; } = new(8);

    [ObservableProperty] public partial int IndicePestana { get; set; }
    [ObservableProperty] public partial bool PuedeListar { get; private set; } = true;
    [ObservableProperty] public partial bool PuedeConfigurar { get; private set; } = true;
    [ObservableProperty] public partial bool PuedePrepararYEnviar { get; private set; } = true;

    // --- Tab 0: Catálogo ---
    [ObservableProperty] public partial string FiltroCodigo { get; set; } = string.Empty;
    [ObservableProperty] public partial bool SoloVigentes { get; set; } = true;
    [ObservableProperty] public partial string FechaReferenciaCatalogo { get; set; } = string.Empty;
    [ObservableProperty] public partial FilaEstructuraCatalogoTabla? EstructuraSeleccionada { get; set; }

    // --- Tab 1: Configurar estructura ---
    [ObservableProperty] public partial string EnteId { get; set; } = string.Empty;
    [ObservableProperty] public partial string CodigoEstructuraConfig { get; set; } = string.Empty;
    [ObservableProperty] public partial string VersionManual { get; set; } = string.Empty;
    [ObservableProperty] public partial string FormatoEstructura { get; set; } = "XML";
    [ObservableProperty] public partial string PatronNombre { get; set; } = string.Empty;
    [ObservableProperty] public partial string Aplicabilidad { get; set; } = string.Empty;
    [ObservableProperty] public partial string VigenteDesde { get; set; } = string.Empty;
    [ObservableProperty] public partial string VigenteHasta { get; set; } = string.Empty;
    [ObservableProperty] public partial string RequiereEstructuraId { get; set; } = string.Empty;
    [ObservableProperty] public partial string CerrarEstructuraAnteriorId { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaCierreAnterior { get; set; } = string.Empty;

    [ObservableProperty] public partial string OrdenCampoTexto { get; set; } = "1";
    [ObservableProperty] public partial string NombreCampo { get; set; } = string.Empty;
    [ObservableProperty] public partial string DominioCampo { get; set; } = string.Empty;
    [ObservableProperty] public partial string LongitudCampoTexto { get; set; } = "50";
    [ObservableProperty] public partial bool CampoObligatorio { get; set; } = true;
    [ObservableProperty] public partial string OrigenCampo { get; set; } = string.Empty;
    [ObservableProperty] public partial string CatalogoCampoId { get; set; } = string.Empty;
    [ObservableProperty] public partial FilaCampoEstructuraEntrada? CampoSeleccionado { get; set; }

    [ObservableProperty] public partial string DescripcionRegla { get; set; } = string.Empty;
    [ObservableProperty] public partial string CuentaReglaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string FiltroRegla { get; set; } = string.Empty;
    [ObservableProperty] public partial string ToleranciaReglaTexto { get; set; } = "0.00";
    [ObservableProperty] public partial FilaReglaCuadreEntrada? ReglaSeleccionada { get; set; }
    [ObservableProperty] public partial string ResumenConfiguracion { get; private set; } = string.Empty;

    // --- Tab 2: Preparar y enviar ---
    [ObservableProperty] public partial string PeriodoPrepararId { get; set; } = string.Empty;
    [ObservableProperty] public partial string CodigoEstructuraPreparar { get; set; } = string.Empty;
    [ObservableProperty] public partial bool EsCargaInicial { get; set; }
    [ObservableProperty] public partial string ReemplazaEmisionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ReglaValorId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ValorReglaTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial FilaValorReglaEntrada? ValorReglaSeleccionado { get; set; }
    [ObservableProperty] public partial bool TieneArchivoGenerado { get; private set; }
    [ObservableProperty] public partial string ResumenPreparacion { get; private set; } = string.Empty;

    [ObservableProperty] public partial string ReporteEnvioId { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaEnvioUtc { get; set; } = string.Empty;
    [ObservableProperty] public partial bool AcuseAceptado { get; set; } = true;
    [ObservableProperty] public partial string AcuseRecibo { get; set; } = string.Empty;
    [ObservableProperty] public partial string AcuseArchivoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenEnvio { get; private set; } = string.Empty;

    /// <inheritdoc />
    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        var puedeConfigurar = !sesion.EsAuditor && sesion.TienePermiso("d10.configurar_estructuras_de_reporte");
        var puedePreparar = !sesion.EsAuditor && sesion.TienePermiso("d10.generar_estructura_y_registrar_su_envio_manual");
        var puedeListar = sesion.EsAuditor || sesion.EsContador || puedeConfigurar || puedePreparar;
        EstablecerAutorizacion(puedeListar, puedeConfigurar, puedePreparar);
    }

    internal void EstablecerAutorizacion(bool puedeListar, bool puedeConfigurar, bool puedePrepararYEnviar)
    {
        PuedeListar = puedeListar;
        PuedeConfigurar = puedeConfigurar;
        PuedePrepararYEnviar = puedePrepararYEnviar;
        IndicePestana = puedeListar ? 0 : puedeConfigurar ? 1 : 2;
    }

    internal void ConectarGuardador(Func<string, byte[], CancellationToken, Task<bool>> guardador) =>
        _guardarArchivo = guardador;

    partial void OnEstructuraSeleccionadaChanged(FilaEstructuraCatalogoTabla? value)
    {
        if (value is not null)
        {
            CodigoEstructuraPreparar = value.Codigo;
            RequiereEstructuraId = value.EstructuraId;
        }
    }

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        if (Canal.Operativo.UltimoPeriodoContableId is { Length: > 0 } periodoId)
        {
            PeriodoPrepararId = periodoId;
        }

        if (Canal.Operativo.UltimoReporteEmitidoId is { Length: > 0 } reporteId)
        {
            ReporteEnvioId = reporteId;
        }
    }

    [RelayCommand]
    private async Task ListarEstructurasAsync(CancellationToken ct)
    {
        if (!FormatosOperativos.TryParseFechaIsoOpcional(FechaReferenciaCatalogo, out var fechaRef))
        {
            PublicarAviso(TipoNotificacion.Error, "La fecha de referencia debe usar formato DD/MM/AAAA.");
            return;
        }

        await EjecutarConsultaAsync(
            () => UsuarioActualId is not null && !Ocupado && PuedeListar,
            async token =>
            {
                using var llamada = Canal.Cliente<ServicioReportesEIndicadores.ServicioReportesEIndicadoresClient>()
                    .ListarEstructurasReporteAsync(
                        new ListarEstructurasReporteSolicitud
                        {
                            CodigoFiltro = FiltroCodigo.Trim(),
                            SoloVigentes = SoloVigentes,
                            FechaReferencia = fechaRef,
                        },
                        deadline: Plazo(),
                        cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                _estructuras.Clear();
                foreach (var e in r.Estructuras)
                {
                    _estructuras.Add(new FilaEstructuraCatalogoTabla(
                        e.EstructuraId,
                        e.Codigo,
                        e.VersionManual,
                        e.Formato,
                        e.Aplicabilidad,
                        e.VigenteDesde,
                        e.CantidadCampos,
                        e.CantidadReglasCuadre));
                }

                PaginadorEstructuras.RefrescarFuente(_estructuras);
                PublicarAviso(TipoNotificacion.Informacion,
                    _estructuras.Count == 0
                        ? "No se encontraron estructuras para el filtro indicado."
                        : $"Se cargaron {_estructuras.Count} estructuras.");
            },
            LimpiarCatalogo,
            () => _estructuras.Count > 0,
            "No se pudo listar el catálogo de estructuras.",
            ct);
    }

    [RelayCommand]
    private void LimpiarCatalogoFiltro()
    {
        FiltroCodigo = FechaReferenciaCatalogo = string.Empty;
        SoloVigentes = true;
        LimpiarCatalogo();
    }

    [RelayCommand]
    private void AgregarCampoEstructura()
    {
        if (!FormatosOperativos.TryParseEntero(OrdenCampoTexto, 1, 500, out var orden)
            || string.IsNullOrWhiteSpace(NombreCampo)
            || string.IsNullOrWhiteSpace(DominioCampo)
            || !FormatosOperativos.TryParseEntero(LongitudCampoTexto, 1, 10_000, out var longitud)
            || string.IsNullOrWhiteSpace(OrigenCampo)
            || !FormatosOperativos.TryParseUuidOpcional(CatalogoCampoId, out var catalogoId))
        {
            PublicarAviso(TipoNotificacion.Error, "Complete orden, nombre, dominio, longitud, origen y identificador opcional de catálogo.");
            return;
        }

        CamposEntrada.Add(new FilaCampoEstructuraEntrada(
            orden,
            NombreCampo.Trim(),
            DominioCampo.Trim(),
            longitud,
            CampoObligatorio,
            OrigenCampo.Trim(),
            catalogoId));
        OrdenCampoTexto = (orden + 1).ToString(CultureInfo.InvariantCulture);
        NombreCampo = DominioCampo = OrigenCampo = CatalogoCampoId = string.Empty;
    }

    [RelayCommand]
    private void QuitarCampoEstructura()
    {
        if (CampoSeleccionado is { } campo)
        {
            CamposEntrada.Remove(campo);
            CampoSeleccionado = null;
        }
    }

    [RelayCommand]
    private void AgregarReglaCuadre()
    {
        if (string.IsNullOrWhiteSpace(DescripcionRegla)
            || !FormatosOperativos.TryParseUuidOpcional(CuentaReglaId, out var cuentaId)
            || !FormatosOperativos.TryParseCentavos(ToleranciaReglaTexto, out var toleranciaCentavos, permitirCero: true))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese descripción de la regla, tolerancia válida en USD y identificador opcional de cuenta.");
            return;
        }

        ReglasEntrada.Add(new FilaReglaCuadreEntrada(
            DescripcionRegla.Trim(),
            cuentaId,
            FiltroRegla.Trim(),
            toleranciaCentavos,
            FormatosOperativos.FormatearDolares(toleranciaCentavos)));
        DescripcionRegla = CuentaReglaId = FiltroRegla = string.Empty;
        ToleranciaReglaTexto = "0.00";
    }

    [RelayCommand]
    private void QuitarReglaCuadre()
    {
        if (ReglaSeleccionada is { } regla)
        {
            ReglasEntrada.Remove(regla);
            ReglaSeleccionada = null;
        }
    }

    [RelayCommand]
    private async Task ConfigurarEstructuraAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeConfigurar)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(EnteId, out var enteId)
            || string.IsNullOrWhiteSpace(CodigoEstructuraConfig)
            || string.IsNullOrWhiteSpace(VersionManual)
            || string.IsNullOrWhiteSpace(PatronNombre)
            || string.IsNullOrWhiteSpace(Aplicabilidad)
            || !FormatosOperativos.TryParseFechaIso(VigenteDesde, out var desde)
            || !FormatosOperativos.TryParseFechaIsoOpcional(VigenteHasta, out var hasta)
            || !FormatosOperativos.TryParseUuidOpcional(RequiereEstructuraId, out var reqId)
            || !FormatosOperativos.TryParseUuidOpcional(CerrarEstructuraAnteriorId, out var cerrarId)
            || !FormatosOperativos.TryParseFechaIsoOpcional(FechaCierreAnterior, out var fechaCierre))
        {
            PublicarAviso(TipoNotificacion.Error, "Verifique ente, código, versión, patrón, aplicabilidad, fechas y identificadores opcionales.");
            return;
        }

        var solicitud = new ConfigurarEstructuraReporteSolicitud
        {
            EnteId = enteId.ToString("D"),
            Codigo = CodigoEstructuraConfig.Trim(),
            VersionManual = VersionManual.Trim(),
            Formato = string.IsNullOrWhiteSpace(FormatoEstructura) ? "XML" : FormatoEstructura,
            PatronNombre = PatronNombre.Trim(),
            Aplicabilidad = Aplicabilidad.Trim(),
            VigenteDesde = desde,
            VigenteHasta = hasta,
            RequiereEstructuraId = reqId,
            CerrarEstructuraAnteriorId = cerrarId,
            FechaCierreAnterior = fechaCierre,
        };
        solicitud.Campos.AddRange(CamposEntrada.Select(static c => new CampoEstructuraSolicitud
        {
            Orden = c.Orden,
            Nombre = c.Nombre,
            Dominio = c.Dominio,
            Longitud = c.Longitud,
            Obligatorio = c.Obligatorio,
            Origen = c.Origen,
            CatalogoId = c.CatalogoId,
        }));
        solicitud.ReglasCuadre.AddRange(ReglasEntrada.Select(static r => new ReglaCuadreSolicitud
        {
            Descripcion = r.Descripcion,
            CuentaContableId = r.CuentaContableId,
            Filtro = r.Filtro,
            ToleranciaCentavos = r.ToleranciaCentavos,
        }));

        await EjecutarEscrituraAsync(
            "D10.ConfigurarEstructuraReporte",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioReportesEIndicadores.ServicioReportesEIndicadoresClient>()
                    .ConfigurarEstructuraReporteAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Estructura is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo configurar la estructura." },
            r =>
            {
                var e = r.Estructura!;
                CodigoEstructuraPreparar = e.Codigo;
                ResumenConfiguracion = $"Estructura {e.Codigo} v{e.VersionManual} ({e.Formato}) · Campos: {e.CantidadCampos} · Reglas: {e.CantidadReglasCuadre}";
                PublicarAviso(TipoNotificacion.Exito, $"Estructura {e.Codigo} configurada.");
            },
            ct);
    }

    [RelayCommand]
    private void AgregarValorRegla()
    {
        if (string.IsNullOrWhiteSpace(ReglaValorId)
            || !FormatosOperativos.TryParseCentavos(ValorReglaTexto, out var valorCentavos, permitirCero: true))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese el identificador de regla y el valor numérico en USD.");
            return;
        }

        ValoresReglaEntrada.Add(new FilaValorReglaEntrada(
            ReglaValorId.Trim(),
            valorCentavos,
            FormatosOperativos.FormatearDolares(valorCentavos)));
        ReglaValorId = ValorReglaTexto = string.Empty;
    }

    [RelayCommand]
    private void QuitarValorRegla()
    {
        if (ValorReglaSeleccionado is { } item)
        {
            ValoresReglaEntrada.Remove(item);
            ValorReglaSeleccionado = null;
        }
    }

    [RelayCommand]
    private async Task PrepararEstructuraAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedePrepararYEnviar)
        {
            return;
        }

        var perTexto = string.IsNullOrWhiteSpace(PeriodoPrepararId) ? Canal.Operativo.UltimoPeriodoContableId : PeriodoPrepararId;
        if (!FormatosOperativos.TryParseUuid(perTexto, out var periodoId)
            || string.IsNullOrWhiteSpace(CodigoEstructuraPreparar)
            || !FormatosOperativos.TryParseUuidOpcional(ReemplazaEmisionId, out var reemplazaId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese identificador del período contable, código de estructura y identificador opcional de reemplazo.");
            return;
        }

        var solicitud = new PrepararEstructuraSolicitud
        {
            PeriodoContableId = periodoId.ToString("D"),
            CodigoEstructura = CodigoEstructuraPreparar.Trim(),
            EsCargaInicial = EsCargaInicial,
            ReemplazaEmisionId = reemplazaId,
        };
        foreach (var item in ValoresReglaEntrada)
        {
            solicitud.ValoresReportadosPorRegla[item.ReglaCuadreId] = item.ValorCentavos;
        }

        await EjecutarEscrituraAsync(
            "D10.PrepararEstructura",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioReportesEIndicadores.ServicioReportesEIndicadoresClient>()
                    .PrepararEstructuraAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Resultado is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo preparar la estructura." },
            r =>
            {
                var res = r.Resultado!;
                Canal.Operativo.UltimoPeriodoContableId = res.PeriodoContableId;
                Canal.Operativo.UltimoReporteEmitidoId = res.ReporteEmitidoId;
                ReporteEnvioId = res.ReporteEmitidoId;

                _archivoGeneradoBytes = null;
                _archivoGeneradoNombre = string.Empty;
                TieneArchivoGenerado = false;
                if (!string.IsNullOrWhiteSpace(res.ContenidoBase64))
                {
                    try
                    {
                        _archivoGeneradoBytes = Convert.FromBase64String(res.ContenidoBase64);
                        _archivoGeneradoNombre = string.IsNullOrWhiteSpace(res.NombreArchivo)
                            ? $"{res.CodigoEstructura}-v{res.Version}.txt"
                            : res.NombreArchivo;
                        TieneArchivoGenerado = _archivoGeneradoBytes.Length > 0;
                    }
                    catch (FormatException)
                    {
                        _archivoGeneradoBytes = null;
                        TieneArchivoGenerado = false;
                    }
                }

                _resultadosCuadre.Clear();
                foreach (var c in res.Cuadres)
                {
                    _resultadosCuadre.Add(new FilaResultadoCuadreTabla(
                        c.ReglaCuadreId,
                        c.Descripcion,
                        FormatosOperativos.FormatearDolares(c.ValorEstructuraCentavos),
                        FormatosOperativos.FormatearDolares(c.ValorContableCentavos),
                        FormatosOperativos.FormatearDolares(c.DiferenciaCentavos),
                        c.Resultado));
                }

                PaginadorCuadres.RefrescarFuente(_resultadosCuadre);
                ResumenPreparacion =
                    $"Emisión {res.ReporteEmitidoId} · {res.CodigoEstructura} v{res.Version} ({res.Estado}) · Validado: {(res.Validado ? "Sí" : "No")} · " +
                    $"Archivo {res.NombreArchivo} · SHA-256: {res.HuellaSha256}";
                PublicarAviso(res.Validado ? TipoNotificacion.Exito : TipoNotificacion.Advertencia,
                    res.Validado ? "Estructura preparada y validada." : "Estructura generada con diferencias de cuadre.");
            },
            ct);
    }

    [RelayCommand]
    private async Task GuardarArchivoEstructuraAsync(CancellationToken ct)
    {
        if (!TieneArchivoGenerado || _archivoGeneradoBytes is not { Length: > 0 } datos || _guardarArchivo is null)
        {
            PublicarAviso(TipoNotificacion.Advertencia, "No hay archivo generado en memoria para guardar.");
            return;
        }

        Ocupado = true;
        try
        {
            var guardado = await _guardarArchivo(_archivoGeneradoNombre, datos, ct);
            if (guardado)
            {
                PublicarAviso(TipoNotificacion.Exito, $"Archivo guardado: {_archivoGeneradoNombre}.");
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
        {
            PublicarAviso(TipoNotificacion.Error, "No se pudo guardar el archivo de estructura en la ubicación seleccionada.");
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task RegistrarEnvioEstructuraAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedePrepararYEnviar)
        {
            return;
        }

        var repTexto = string.IsNullOrWhiteSpace(ReporteEnvioId) ? Canal.Operativo.UltimoReporteEmitidoId : ReporteEnvioId;
        if (!FormatosOperativos.TryParseUuid(repTexto, out var reporteId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese un identificador válido de reporte emitido.");
            return;
        }

        var fechaEnvio = FechaEnvioUtc.Trim();
        if (fechaEnvio.Length > 0 && (!fechaEnvio.EndsWith('Z')
            || !DateTimeOffset.TryParse(fechaEnvio, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out _)))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese la fecha y hora de envío UTC en formato DD/MM/AAAA HH:mm:ssZ.");
            return;
        }

        var solicitud = new RegistrarEnvioEstructuraSolicitud
        {
            ReporteEmitidoId = reporteId.ToString("D"),
            FechaEnvioUtc = fechaEnvio,
        };

        await EjecutarEscrituraAsync(
            "D10.RegistrarEnvioEstructura",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioReportesEIndicadores.ServicioReportesEIndicadoresClient>()
                    .RegistrarEnvioEstructuraAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Resultado is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo registrar el envío de la estructura." },
            r =>
            {
                var d = r.Resultado!;
                ResumenEnvio = $"Reporte {d.ReporteEmitidoId} · Estado {d.EstadoEmision} · Enviado {d.EnviadoUtc}";
                PublicarAviso(TipoNotificacion.Exito, $"Envío manual registrado ({d.EstadoEmision}).");
            },
            ct);
    }

    [RelayCommand]
    private async Task RegistrarAcuseEstructuraAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedePrepararYEnviar)
        {
            return;
        }

        var repTexto = string.IsNullOrWhiteSpace(ReporteEnvioId) ? Canal.Operativo.UltimoReporteEmitidoId : ReporteEnvioId;
        if (!FormatosOperativos.TryParseUuid(repTexto, out var reporteId)
            || string.IsNullOrWhiteSpace(AcuseRecibo)
            || !FormatosOperativos.TryParseUuidOpcional(AcuseArchivoId, out var archivoId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese identificador del reporte emitido, número de acuse y identificador opcional del archivo.");
            return;
        }

        var solicitud = new RegistrarAcuseEstructuraSolicitud
        {
            ReporteEmitidoId = reporteId.ToString("D"),
            Aceptado = AcuseAceptado,
            AcuseRecibo = AcuseRecibo.Trim(),
            AcuseArchivoId = archivoId,
        };

        await EjecutarEscrituraAsync(
            "D10.RegistrarAcuseEstructura",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioReportesEIndicadores.ServicioReportesEIndicadoresClient>()
                    .RegistrarAcuseEstructuraAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Resultado is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo registrar el acuse de recibo." },
            r =>
            {
                var d = r.Resultado!;
                ResumenEnvio = $"Reporte {d.ReporteEmitidoId} · Estado {d.EstadoEmision} · Acuse {d.AcuseRecibo}";
                PublicarAviso(TipoNotificacion.Exito, $"Acuse registrado ({d.EstadoEmision}).");
            },
            ct);
    }

    private void LimpiarCatalogo()
    {
        _estructuras.Clear();
        EstructuraSeleccionada = null;
        PaginadorEstructuras.RefrescarFuente(_estructuras);
    }

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        CancelarConsultaActiva(ListarEstructurasCommand);
    }

    protected override void AlLiberar()
    {
        CancelarConsultaActiva(ListarEstructurasCommand);
        _guardarArchivo = null;
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        FiltroCodigo = FechaReferenciaCatalogo = string.Empty;
        SoloVigentes = true;
        LimpiarCatalogo();

        EnteId = CodigoEstructuraConfig = VersionManual = PatronNombre = Aplicabilidad = VigenteDesde = VigenteHasta =
            RequiereEstructuraId = CerrarEstructuraAnteriorId = FechaCierreAnterior = NombreCampo = DominioCampo =
            OrigenCampo = CatalogoCampoId = DescripcionRegla = CuentaReglaId = FiltroRegla = ResumenConfiguracion = string.Empty;
        FormatoEstructura = "XML";
        OrdenCampoTexto = "1";
        LongitudCampoTexto = "50";
        CampoObligatorio = true;
        ToleranciaReglaTexto = "0.00";
        CampoSeleccionado = null;
        ReglaSeleccionada = null;
        CamposEntrada.Clear();
        ReglasEntrada.Clear();

        PeriodoPrepararId = CodigoEstructuraPreparar = ReemplazaEmisionId = ReglaValorId = ValorReglaTexto =
            ResumenPreparacion = ReporteEnvioId = FechaEnvioUtc = AcuseRecibo = AcuseArchivoId = ResumenEnvio = string.Empty;
        EsCargaInicial = false;
        AcuseAceptado = true;
        ValorReglaSeleccionado = null;
        ValoresReglaEntrada.Clear();
        _archivoGeneradoBytes = null;
        _archivoGeneradoNombre = string.Empty;
        TieneArchivoGenerado = false;
        _resultadosCuadre.Clear();
        PaginadorCuadres.RefrescarFuente(_resultadosCuadre);
    }
}
