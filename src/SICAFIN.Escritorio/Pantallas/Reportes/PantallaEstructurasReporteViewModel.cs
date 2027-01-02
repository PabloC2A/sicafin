using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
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
    int CantidadReglasCuadre) : IOpcionEtiqueta
{
    public string EnteId { get; init; } = string.Empty;
    public string Etiqueta => Codigo;

    public string FormatoVisible => Formato switch { "ZIP_XML_MD5" => "ZIP · XML y MD5", "XML_UAFE" => "XML UAFE", "ZIP" => "ZIP", _ => "Otro formato" };
}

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
    string ToleranciaTexto)
{
    public string CuentaVisible { get; init; } = string.Empty;
}

/// <summary>Valor reportado manual asociado a una regla al preparar estructura.</summary>
public sealed record FilaValorReglaEntrada(
    string ReglaCuadreId,
    long ValorCentavos,
    string ValorTexto)
{
    public string ReferenciaVisible => ReferenciaCorta(ReglaCuadreId);
    internal static string ReferenciaCorta(string? id) => FormatosOperativos.FormatearReferencia(id?.Trim());
}

/// <summary>Resultado confirmado durante la sesión actual.</summary>
public sealed record FilaResultadoEstructuraSesion(string Tipo, string Referencia, string Fecha, string Resultado)
{
    public string TipoEstadoSemantico => Resultado.Contains("error", StringComparison.OrdinalIgnoreCase)
        || Resultado.Contains("rechaz", StringComparison.OrdinalIgnoreCase) ? "rechazada"
        : Resultado.Contains("confirm", StringComparison.OrdinalIgnoreCase)
            || Resultado.Contains("generad", StringComparison.OrdinalIgnoreCase) ? "aprobada" : "pendiente";
}
public sealed record OpcionEnteRegulador(string Id, string Etiqueta) : IOpcionEtiqueta;
public sealed record OpcionCatalogoEstructura(string Id, string Etiqueta) : IOpcionEtiqueta;

/// <summary>Resultado de validación de cuadre devuelto al preparar una estructura.</summary>
public sealed record FilaResultadoCuadreTabla(
    string ReglaCuadreId,
    string Descripcion,
    string ValorEstructura,
    string ValorContable,
    string Diferencia,
    string Resultado)
{
    public bool TieneDiferencia => Resultado is "DIFERENCIA" or "NO_CUADRA" or "INCONSISTENTE";
    public string TipoEstadoSemantico => Resultado switch
    {
        "CUADRA" or "OK" or "VALIDO" => "aprobada",
        "DIFERENCIA" or "NO_CUADRA" or "INCONSISTENTE" => "rechazada",
        _ => "pendiente"
    };
    public string ResultadoVisible => Resultado switch
    {
        "CUADRA" or "OK" or "VALIDO" => "Conforme",
        "DIFERENCIA" or "NO_CUADRA" or "INCONSISTENTE" => "Con diferencias",
        _ => "Resultado no reconocido"
    };
}

/// <summary>Configuración, listado, preparación con archivo descargable y envío manual de estructuras.</summary>
public sealed partial class PantallaEstructurasReporteViewModel : PantallaEscrituraViewModel, IPantalla
{
    public PantallaEstructurasReporteViewModel(CanalServicio canal) : base(canal)
    {
        CamposEntrada.CollectionChanged += (_, _) => NotificarConfiguracion();
        ReglasEntrada.CollectionChanged += (_, _) => NotificarConfiguracion();
        ValoresReglaEntrada.CollectionChanged += (_, _) => InvalidarPreparacion();
    }
    private readonly List<FilaEstructuraCatalogoTabla> _estructuras = [];
    public ObservableCollection<FilaEstructuraCatalogoTabla> EstructurasDisponibles { get; } = [];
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
        CatalogoPermisos.ConfigurarEstructurasDeReporte,
        CatalogoPermisos.GenerarEstructuraYRegistrarSuEnvioManual,
    ];


    public sealed record OpcionFormato(string Codigo, string Etiqueta);

    public IReadOnlyList<OpcionFormato> OpcionesFormato { get; } =
        [new("ZIP", "ZIP"), new("ZIP_XML_MD5", "ZIP · XML y MD5"), new("XML_UAFE", "XML UAFE")];

    public IReadOnlyList<string> FormatosEstructura => OpcionesFormato.Select(x => x.Codigo).ToArray();
    public OpcionFormato? FormatoSeleccionado
    {
        get => OpcionesFormato.FirstOrDefault(x => x.Codigo == FormatoEstructura);
        set
        {
            if (value is not null)
            {
                FormatoEstructura = value.Codigo;
            }
        }
    }

    public ObservableCollection<FilaCampoEstructuraEntrada> CamposEntrada { get; } = [];
    public ObservableCollection<FilaReglaCuadreEntrada> ReglasEntrada { get; } = [];
    public ObservableCollection<FilaValorReglaEntrada> ValoresReglaEntrada { get; } = [];
    public PaginadorLista<FilaEstructuraCatalogoTabla> PaginadorEstructuras { get; } = new(8);
    public PaginadorLista<FilaResultadoCuadreTabla> PaginadorCuadres { get; } = new(8);
    public ObservableCollection<FilaResultadoEstructuraSesion> ResultadosSesion { get; } = [];
    public PaginadorLista<FilaResultadoEstructuraSesion> PaginadorResultadosSesion { get; } = new(8);
    public ObservableCollection<OpcionCuentaContableCatalogo> CuentasContablesDisponibles { get; } = [];
    public ObservableCollection<OpcionEnteRegulador> EntesDisponibles { get; } = [];
    public ObservableCollection<OpcionCatalogoEstructura> CatalogosDisponibles { get; } = [];

    [ObservableProperty] public partial int IndicePestana { get; set; }
    [ObservableProperty] public partial bool PuedeListar { get; private set; } = true;
    [ObservableProperty] public partial bool PuedeConfigurar { get; private set; } = true;
    [ObservableProperty] public partial bool PuedePrepararYEnviar { get; private set; } = true;
    [ObservableProperty] public partial OpcionCuentaContableCatalogo? CuentaReglaSeleccionada { get; set; }
    [ObservableProperty] public partial OpcionEnteRegulador? EnteSeleccionado { get; set; }
    [ObservableProperty] public partial OpcionCatalogoEstructura? CatalogoCampoSeleccionado { get; set; }

    // --- Tab 0: Catálogo ---
    [ObservableProperty] public partial string FiltroCodigo { get; set; } = string.Empty;
    [ObservableProperty] public partial bool SoloVigentes { get; set; } = true;
    [ObservableProperty] public partial string FechaReferenciaCatalogo { get; set; } = string.Empty;
    [ObservableProperty] public partial FilaEstructuraCatalogoTabla? EstructuraSeleccionada { get; set; }

    // --- Tab 1: Configurar estructura ---
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenEnte))]
    public partial string EnteId { get; set; } = string.Empty;

    [ObservableProperty] public partial string CodigoEstructuraConfig { get; set; } = string.Empty;
    [ObservableProperty] public partial string VersionManual { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FormatoSeleccionado))]
    public partial string FormatoEstructura { get; set; } = "ZIP";
    [ObservableProperty] public partial string PatronNombre { get; set; } = string.Empty;
    [ObservableProperty] public partial string Aplicabilidad { get; set; } = string.Empty;
    [ObservableProperty] public partial string VigenteDesde { get; set; } = string.Empty;
    [ObservableProperty] public partial string VigenteHasta { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenRequiereEstructura))]
    public partial string RequiereEstructuraId { get; set; } = string.Empty;

    [ObservableProperty] public partial string CerrarEstructuraAnteriorId { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaCierreAnterior { get; set; } = string.Empty;

    [ObservableProperty] public partial string OrdenCampoTexto { get; set; } = "1";
    [ObservableProperty] public partial string NombreCampo { get; set; } = string.Empty;
    [ObservableProperty] public partial string DominioCampo { get; set; } = string.Empty;
    [ObservableProperty] public partial string LongitudCampoTexto { get; set; } = "50";
    [ObservableProperty] public partial bool CampoObligatorio { get; set; } = true;
    [ObservableProperty] public partial string OrigenCampo { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenCatalogoCampo))]
    public partial string CatalogoCampoId { get; set; } = string.Empty;

    [ObservableProperty] public partial FilaCampoEstructuraEntrada? CampoSeleccionado { get; set; }

    [ObservableProperty] public partial string DescripcionRegla { get; set; } = string.Empty;
    [ObservableProperty] public partial string CuentaReglaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string FiltroRegla { get; set; } = string.Empty;
    [ObservableProperty] public partial string ToleranciaReglaTexto { get; set; } = "0.00";
    [ObservableProperty] public partial FilaReglaCuadreEntrada? ReglaSeleccionada { get; set; }
    [ObservableProperty] public partial string ResumenConfiguracion { get; private set; } = string.Empty;

    // --- Tab 2: Preparar y enviar ---
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenPeriodoPreparar))]
    public partial string PeriodoPrepararId { get; set; } = string.Empty;

    [ObservableProperty] public partial string CodigoEstructuraPreparar { get; set; } = string.Empty;
    [ObservableProperty] public partial bool EsCargaInicial { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenReemplazaEmision))]
    public partial string ReemplazaEmisionId { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenReglaValor))]
    public partial string ReglaValorId { get; set; } = string.Empty;

    [ObservableProperty] public partial string ValorReglaTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial FilaValorReglaEntrada? ValorReglaSeleccionado { get; set; }
    [ObservableProperty] public partial bool TieneArchivoGenerado { get; private set; }
    [ObservableProperty] public partial string ResumenPreparacion { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenReporteEnvio))]
    public partial string ReporteEnvioId { get; set; } = string.Empty;

    [ObservableProperty] public partial string FechaEnvioUtc { get; set; } = string.Empty;
    [ObservableProperty] public partial bool AcuseAceptado { get; set; } = true;
    [ObservableProperty] public partial string AcuseRecibo { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenAcuseArchivo))]
    public partial string AcuseArchivoId { get; set; } = string.Empty;

    [ObservableProperty] public partial string ResumenEnvio { get; private set; } = string.Empty;

    public string ResumenEnte => FormatearResumenOpcional(EnteId, "Sin ente regulador vinculado.", "Ente regulador");
    public string ResumenRequiereEstructura => FormatearResumenOpcional(RequiereEstructuraId, "Sin estructura previa requerida (opcional). Elige una fila del catálogo.", "Estructura requerida");
    public string ResumenCatalogoCampo => FormatearResumenOpcional(CatalogoCampoId, "Sin catálogo de campo vinculado (opcional).", "Catálogo vinculado");
    public string ResumenPeriodoPreparar => string.IsNullOrWhiteSpace(PeriodoPrepararId)
        ? "No hay un período contable en esta sesión. Abra el período correspondiente en Contabilidad y vuelva aquí."
        : "Se usará el período contable vinculado a esta sesión.";
    public string ResumenReemplazaEmision => FormatearResumenOpcional(ReemplazaEmisionId, "Sin emisión anterior a reemplazar (opcional).", "Emisión reemplazada");
    public string ResumenReglaValor => FormatearResumenOpcional(ReglaValorId, "Sin regla de cuadre vinculada (opcional).", "Regla de cuadre");
    public string ResumenReporteEnvio => string.IsNullOrWhiteSpace(ReporteEnvioId)
        ? "Genere el archivo de la estructura antes de registrar su envío."
        : FormatearResumenOpcional(ReporteEnvioId, string.Empty, "Emisión preparada");
    public string ResumenAcuseArchivo => FormatearResumenOpcional(AcuseArchivoId, "Sin archivo de acuse adjunto (opcional).", "Archivo de acuse");

    private static string FormatearResumenOpcional(string valor, string vacio, string etiqueta) =>
        string.IsNullOrWhiteSpace(valor) ? vacio : $"{etiqueta} vinculada · {FilaValorReglaEntrada.ReferenciaCorta(valor)}.";

    public string IndicadorCatalogo => $"{_estructuras.Count} estructuras en el resultado";
    public string IndicadorConfiguracion => $"{CamposEntrada.Count} campos · {ReglasEntrada.Count} reglas";
    public string IndicadorCuadres => $"{_resultadosCuadre.Count} cuadres · {_resultadosCuadre.Count(x => x.TieneDiferencia)} con diferencias";
    public string TotalEstructuras => _estructuras.Count.ToString(CultureInfo.InvariantCulture);
    public string TotalCamposCatalogo => _estructuras.Sum(x => (long)x.CantidadCampos).ToString(CultureInfo.InvariantCulture);
    public string TotalReglasCatalogo => _estructuras.Sum(x => (long)x.CantidadReglasCuadre).ToString(CultureInfo.InvariantCulture);
    public string TotalCampos => CamposEntrada.Count.ToString(CultureInfo.InvariantCulture);
    public string TotalReglas => ReglasEntrada.Count.ToString(CultureInfo.InvariantCulture);
    public string TotalCuadres => _resultadosCuadre.Count.ToString(CultureInfo.InvariantCulture);
    public string TotalDiferencias => _resultadosCuadre.Count(x => x.TieneDiferencia).ToString(CultureInfo.InvariantCulture);
    private void NotificarCatalogo()
    {
        OnPropertyChanged(nameof(IndicadorCatalogo));
        OnPropertyChanged(nameof(TotalEstructuras));
        OnPropertyChanged(nameof(TotalCamposCatalogo));
        OnPropertyChanged(nameof(TotalReglasCatalogo));
    }
    private void NotificarConfiguracion()
    {
        OnPropertyChanged(nameof(IndicadorConfiguracion));
        OnPropertyChanged(nameof(TotalCampos));
        OnPropertyChanged(nameof(TotalReglas));
    }
    private void NotificarCuadres()
    {
        OnPropertyChanged(nameof(IndicadorCuadres));
        OnPropertyChanged(nameof(TotalCuadres));
        OnPropertyChanged(nameof(TotalDiferencias));
    }
    private int _versionPreparacion;
    private string _reportePreparado = string.Empty;

    private void InvalidarPreparacion()
    {
        _versionPreparacion++;
        _archivoGeneradoBytes = null;
        _archivoGeneradoNombre = string.Empty;
        TieneArchivoGenerado = false;
        ResumenPreparacion = ResumenEnvio = string.Empty;
        _resultadosCuadre.Clear();
        PaginadorCuadres.RefrescarFuente(_resultadosCuadre);
        NotificarCuadres();
        if (_reportePreparado.Length > 0 && ReporteEnvioId == _reportePreparado)
        {
            ReporteEnvioId = string.Empty;
        }

        _reportePreparado = string.Empty;
    }

    partial void OnCodigoEstructuraPrepararChanged(string value) => InvalidarPreparacion();
    partial void OnPeriodoPrepararIdChanged(string value) => InvalidarPreparacion();
    partial void OnReemplazaEmisionIdChanged(string value) => InvalidarPreparacion();
    partial void OnEsCargaInicialChanged(bool value) => InvalidarPreparacion();
    partial void OnReporteEnvioIdChanged(string value) => ResumenEnvio = string.Empty;
    partial void OnFiltroCodigoChanged(string value) => InvalidarCatalogo();
    partial void OnSoloVigentesChanged(bool value) => InvalidarCatalogo();
    partial void OnFechaReferenciaCatalogoChanged(string value) => InvalidarCatalogo();

    private void InvalidarCatalogo()
    {
        if (ListarEstructurasCommand.IsRunning)
        {
            CancelarConsultaActiva(ListarEstructurasCommand);
        }

        LimpiarCatalogo();
    }

    private bool _reconstruyendoSelectores;

    partial void OnCuentaReglaSeleccionadaChanged(OpcionCuentaContableCatalogo? value)
    {
        if (!_reconstruyendoSelectores)
        {
            CuentaReglaId = value?.CuentaContableId ?? string.Empty;
        }
    }

    partial void OnEnteSeleccionadoChanged(OpcionEnteRegulador? value)
    {
        if (!_reconstruyendoSelectores)
        {
            EnteId = value?.Id ?? string.Empty;
        }
    }

    partial void OnCatalogoCampoSeleccionadoChanged(OpcionCatalogoEstructura? value)
    {
        if (!_reconstruyendoSelectores)
        {
            CatalogoCampoId = value?.Id ?? string.Empty;
        }
    }

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        if (UsuarioActualId is null)
        {
            return;
        }

        var versionSesion = VersionSesion;
        var (cuentas, aviso) = await ConsultasRapidasCanal.ListarCuentasContablesAsync(Canal, Plazo(), ct);
        if (!EsSesionVigente(versionSesion))
        {
            return;
        }

        _reconstruyendoSelectores = true;
        try
        {
            CuentasContablesDisponibles.Clear();
            CuentasContablesDisponibles.Add(new OpcionCuentaContableCatalogo(string.Empty, "Sin cuenta contable vinculada"));
            foreach (var cuenta in cuentas)
            {
                CuentasContablesDisponibles.Add(cuenta);
            }

            CuentaReglaSeleccionada = string.IsNullOrWhiteSpace(CuentaReglaId)
                ? CuentasContablesDisponibles.FirstOrDefault()
                : CuentasContablesDisponibles.FirstOrDefault(x => string.Equals(x.CuentaContableId, CuentaReglaId, StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            _reconstruyendoSelectores = false;
        }

        if (!string.IsNullOrWhiteSpace(aviso))
        {
            PublicarAviso(TipoNotificacion.Advertencia, aviso);
        }

        if (PuedeListar)
        {
            await ListarEstructurasCommand.ExecuteAsync(null);
        }

        if (EsSesionVigente(versionSesion) && PuedeConfigurar)
        {
            await CargarCatalogosConfiguracionAsync(ct);
        }
    }

    [ObservableProperty] public partial string? ErrorCargaCatalogosConfiguracion { get; private set; }

    [RelayCommand]
    private async Task CargarCatalogosConfiguracionAsync(CancellationToken ct)
    {
        ErrorCargaCatalogosConfiguracion = null;
        var versionSesion = VersionSesion;
        await EjecutarConsultaAsync(
            () => PuedeConfigurar && UsuarioActualId is not null && !Ocupado,
            async token =>
            {
                using var llamada = Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                    .ListarCatalogosExternosAsync(new ListarCatalogosExternosSolicitud { IncluirValores = false },
                        deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                if (!EsSesionVigente(versionSesion))
                {
                    return;
                }
                _reconstruyendoSelectores = true;
                try
                {
                    EntesDisponibles.Clear();
                    EntesDisponibles.Add(new OpcionEnteRegulador(string.Empty, "Seleccione un ente regulador"));
                    foreach (var ente in r.Entes.Where(x => !string.IsNullOrWhiteSpace(x.EnteId)))
                    {
                        EntesDisponibles.Add(new OpcionEnteRegulador(ente.EnteId, $"{ente.Codigo} · {ente.Nombre}"));
                    }
                    CatalogosDisponibles.Clear();
                    CatalogosDisponibles.Add(new OpcionCatalogoEstructura(string.Empty, "Sin catálogo de campo (opcional)"));
                    foreach (var catalogo in r.Catalogos.Where(x => !string.IsNullOrWhiteSpace(x.CatalogoId)))
                    {
                        CatalogosDisponibles.Add(new OpcionCatalogoEstructura(catalogo.CatalogoId, $"{catalogo.EnteCodigo} · {catalogo.Nombre}"));
                    }
                    EnteSeleccionado = EntesDisponibles.FirstOrDefault(x => x.Id == EnteId);
                    CatalogoCampoSeleccionado = CatalogosDisponibles.FirstOrDefault(x => x.Id == CatalogoCampoId);
                }
                finally
                {
                    _reconstruyendoSelectores = false;
                }
            },
            () => { },
            () => EntesDisponibles.Count > 0,
            "No se pudieron cargar entes reguladores y catálogos disponibles.", ct,
            mostrarErrorEnVista: detalle =>
            {
                ErrorCargaCatalogosConfiguracion = "El catálogo completo no está disponible para esta sesión. Puede usar entes de estructuras ya listadas; para otras opciones, consulte al administrador.";
                _reconstruyendoSelectores = true;
                try
                {
                    EntesDisponibles.Clear();
                    EntesDisponibles.Add(new OpcionEnteRegulador(string.Empty, "Seleccione un ente regulador"));
                    foreach (var fila in _estructuras.Where(fila => Guid.TryParse(fila.EnteId, out _)).DistinctBy(fila => fila.EnteId))
                    {
                        EntesDisponibles.Add(new OpcionEnteRegulador(fila.EnteId,
                            $"Ente de la estructura {fila.Codigo} · versión {fila.VersionManual}"));
                    }

                    EnteSeleccionado = EntesDisponibles.FirstOrDefault(ente => ente.Id == EnteId);
                    CatalogosDisponibles.Clear();
                    CatalogoCampoSeleccionado = null;
                }
                finally
                {
                    _reconstruyendoSelectores = false;
                }
            });
    }

    /// <inheritdoc />
    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        EntesDisponibles.Clear();
        CatalogosDisponibles.Clear();
        ErrorCargaCatalogosConfiguracion = null;
        ResultadosSesion.Clear();
        PaginadorResultadosSesion.RefrescarFuente(ResultadosSesion);
        var puedeConfigurar = sesion.TieneCapacidad(CatalogoPermisos.ConfigurarEstructurasDeReporte);
        var puedePreparar = sesion.TieneCapacidad(CatalogoPermisos.GenerarEstructuraYRegistrarSuEnvioManual);
        var puedeListar = sesion.TieneCapacidad(CatalogoPermisos.EstructurasReporteLectura) || puedeConfigurar || puedePreparar;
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

    internal void RegistrarResultadoSesion(string tipo, string referencia, string resultado)
    {
        ResultadosSesion.Insert(0, new FilaResultadoEstructuraSesion(
            tipo, referencia, Canal.Reloj.GetLocalNow().ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture), resultado));
        PaginadorResultadosSesion.RefrescarFuente(ResultadosSesion);
    }

    partial void OnEstructuraSeleccionadaChanged(FilaEstructuraCatalogoTabla? value)
    {
        if (value is not null)
        {
            CodigoEstructuraPreparar = value.Codigo;
            RequiereEstructuraId = value.EstructuraId;
        }
    }

    partial void OnEstructuraSeleccionadaChanging(FilaEstructuraCatalogoTabla? oldValue, FilaEstructuraCatalogoTabla? newValue)
    {
        if (oldValue is not null && RequiereEstructuraId == oldValue.EstructuraId)
            RequiereEstructuraId = string.Empty;
        if (oldValue is not null && CodigoEstructuraPreparar == oldValue.Codigo)
            CodigoEstructuraPreparar = string.Empty;
    }

    partial void OnIndicePestanaChanged(int value)
    {
        if (value == 2)
        {
            VincularPeriodoDeSesion();
        }
    }

    private void VincularPeriodoDeSesion()
    {
        PeriodoPrepararId = Guid.TryParse(Canal.Operativo.UltimoPeriodoContableId, out var periodoId)
            ? periodoId.ToString("D")
            : string.Empty;
    }

    [ObservableProperty] public partial string? ErrorCargaEstructuras { get; private set; }

    [RelayCommand]
    private async Task ListarEstructurasAsync(CancellationToken ct)
    {
        ErrorCargaEstructuras = null;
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
                EstructuraSeleccionada = null;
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
                        e.CantidadReglasCuadre)
                    {
                        EnteId = e.EnteId,
                    });
                }

                PaginadorEstructuras.RefrescarFuente(_estructuras);
                EstructurasDisponibles.Clear();
                foreach (var estructura in _estructuras)
                {
                    EstructurasDisponibles.Add(estructura);
                }
                NotificarCatalogo();
            },
            LimpiarCatalogo,
            () => _estructuras.Count > 0,
            "No se pudo listar el catálogo de estructuras.",
            ct, mostrarErrorEnVista: aviso => ErrorCargaEstructuras = aviso);
    }

    [RelayCommand]
    private void LimpiarCatalogoFiltro()
    {
        FiltroCodigo = FechaReferenciaCatalogo = string.Empty;
        SoloVigentes = true;
        InvalidarCatalogo();
    }

    private void LimpiarCatalogo()
    {
        ErrorCargaEstructuras = null;
        _estructuras.Clear();
        EstructurasDisponibles.Clear();
        EstructuraSeleccionada = null;
        PaginadorEstructuras.RefrescarFuente(_estructuras);
        NotificarCatalogo();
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
        FormatoEstructura = "ZIP";
        OrdenCampoTexto = "1";
        LongitudCampoTexto = "50";
        CampoObligatorio = true;
        ToleranciaReglaTexto = "0.00";
        EnteSeleccionado = EntesDisponibles.FirstOrDefault(opcion => string.IsNullOrEmpty(opcion.Id));
        CatalogoCampoSeleccionado = CatalogosDisponibles.FirstOrDefault(opcion => string.IsNullOrEmpty(opcion.Id));
        CampoSeleccionado = null;
        ReglaSeleccionada = null;
        CuentaReglaSeleccionada = CuentasContablesDisponibles.FirstOrDefault();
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
