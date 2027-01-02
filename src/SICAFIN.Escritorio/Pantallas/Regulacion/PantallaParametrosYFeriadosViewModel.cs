using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Contratos.Regulacion;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Parámetros normativos, tasas máximas, alivio financiero, requisitos de cargo y feriados.</summary>
public partial class PantallaParametrosYFeriadosViewModel : PantallaOperativaViewModel
{
    private readonly Dictionary<string, string> _normasPorFeriado = new(StringComparer.OrdinalIgnoreCase);
    /// <inheritdoc />
    public CatalogoReferenciasRegulacion Referencias { get; }

    public PantallaParametrosYFeriadosViewModel(CanalServicio canal) : base(canal)
    {
        Referencias = new(canal, "SEGMENTOS", "GRUPOS");
        Referencias.RecargaCompletada += () =>
        {
            SegmentoId = Referencias.ConservarSeleccion("SEGMENTOS", SegmentoId);
            ReqGrupoId = Referencias.ConservarSeleccion("GRUPOS", ReqGrupoId);
            OnPropertyChanged(nameof(SegmentoId));
            OnPropertyChanged(nameof(ReqGrupoId));
        };
        TablaFeriados.FilaSeleccionada += SeleccionarFeriado;
        TablaParametrosInstitucionales.FilaSeleccionada += SeleccionarParametroInstitucional;
    }

    private void SeleccionarFeriado(FilaTexto fila)
    {
        if (fila.Id is { Length: > 0 } id)
        {
            FeriadoAnteriorId = BajaFeriadoId = id;
            FeriadoFecha = FechaVisible.AFechaIso(fila.C1);
            FeriadoNombre = fila.C2;
            FeriadoAmbito = fila.C3;
            FeriadoDesde = FechaVisible.AFechaIso(fila.C4);
            FeriadoHasta = FechaVisible.AFechaIso(fila.C5 == "Sin término" ? string.Empty : fila.C5);
            var norma = _normasPorFeriado.GetValueOrDefault(id) ?? string.Empty;
            FeriadoNormaSeleccionada = NormasOpcionalesDisponibles.FirstOrDefault(
                n => string.Equals(n.NormaId, norma, StringComparison.OrdinalIgnoreCase));
            FeriadoNormaId = norma;
            FechaCierreAnterior = BajaFeriadoHasta = string.Empty;
            OnPropertyChanged(nameof(ResumenFeriadoAnterior));
            OnPropertyChanged(nameof(ResumenBajaFeriado));
        }
    }

    private void SeleccionarParametroInstitucional(FilaTexto fila)
    {
        if (!string.IsNullOrWhiteSpace(fila.C1))
        {
            InstCodigoParametro = fila.C1;
            InstValorParametroTexto = fila.C2;
            InstUnidadParametro = fila.C3;
            InstVigenteDesde = FechaVisible.AFechaIso(fila.C4);
            InstVigenteHasta = FechaVisible.AFechaIso(fila.C5);
        }
    }

    /// <inheritdoc />
    public virtual string Titulo => "Parámetros y feriados";

    /// <inheritdoc />
    public virtual string Modulo => "Sistema";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.VersionarParametroNormativo];


    private ServicioNormasYParametros.ServicioNormasYParametrosClient Cliente =>
        Canal.Cliente<ServicioNormasYParametros.ServicioNormasYParametrosClient>();

    private ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient ClienteSeguridad =>
        Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>();

    public IReadOnlyList<string> SentidosValidacion { get; } = ["Sin validación", "Máximo", "Mínimo"];
    public IReadOnlyList<string> AmbitosFeriado { get; } = ["Nacional", "Local"];
    public IReadOnlyList<string> AccionesFeriado { get; } = ["Registrar", "Corregir", "Dar de baja"];
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EsAltaFeriado), nameof(EsCorreccionFeriado), nameof(EsAltaOCorreccionFeriado), nameof(EsBajaFeriado), nameof(TituloModalFeriado), nameof(SubtituloModalFeriado))]
    public partial string AccionFeriado { get; set; } = "Registrar";
    [ObservableProperty] public partial bool MostrarSelectorAccionFeriado { get; set; } = true;
    public string TituloModalFeriado => AccionFeriado switch
    {
        "Corregir" => "Editar feriado",
        "Dar de baja" => "Dar de baja feriado",
        _ => "Agregar feriado",
    };
    public string SubtituloModalFeriado => AccionFeriado switch
    {
        "Corregir" => "Corrija las fechas, nombre o ámbito del feriado seleccionado.",
        "Dar de baja" => "Programe el fin de vigencia del feriado seleccionado.",
        _ => "Registre un nuevo feriado en el calendario hábil.",
    };
    public bool EsAltaFeriado => AccionFeriado == "Registrar";
    public bool EsCorreccionFeriado => AccionFeriado == "Corregir";
    public bool EsAltaOCorreccionFeriado => EsAltaFeriado || EsCorreccionFeriado;
    public bool EsBajaFeriado => AccionFeriado == "Dar de baja";

    public TablaTextoViewModel TablaParametrosInstitucionales { get; } = new("CÓDIGO", "VALOR", "UNIDAD", "DESDE", "HASTA");
    public TablaTextoViewModel TablaParametros { get; } = new("CÓDIGO", "VALOR", "UNIDAD", "DESDE", "HASTA");
    public TablaTextoViewModel TablaFeriados { get; } = new("FECHA", "NOMBRE", "ÁMBITO", "DESDE", "HASTA");
    public int CantidadInstitucionales => TablaParametrosInstitucionales.Paginador.TotalRegistros;
    public int CantidadNormativos => TablaParametros.Paginador.TotalRegistros;
    public int CantidadFeriados => TablaFeriados.Paginador.TotalRegistros;

    // Parámetros institucionales versionados (v14 — sin biblioteca jurídica)
    [ObservableProperty] public partial string InstFiltroCodigo { get; set; } = string.Empty;
    [ObservableProperty] public partial string InstCodigoParametro { get; set; } = string.Empty;
    [ObservableProperty] public partial string InstValorParametroTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string InstUnidadParametro { get; set; } = string.Empty;
    [ObservableProperty] public partial string InstVigenteDesde { get; set; } = DateOnly.FromDateTime(TimeProvider.System.GetLocalNow().DateTime).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    [ObservableProperty] public partial string InstVigenteHasta { get; set; } = string.Empty;
    [ObservableProperty] public partial string InstReferenciaOrigen { get; set; } = string.Empty;

    [ObservableProperty] public partial OpcionNormaCatalogo? TasaMaxNormaSeleccionada { get; set; }
    [ObservableProperty] public partial OpcionNormaCatalogo? AlivioNormaSeleccionada { get; set; }
    [ObservableProperty] public partial OpcionNormaCatalogo? FeriadoNormaSeleccionada { get; set; }

    // Parámetros normativos
    [ObservableProperty] public partial string FiltroCodigo { get; set; } = string.Empty;
    [ObservableProperty] public partial bool SoloVigentesParametros { get; set; } = true;
    [ObservableProperty] public partial string FechaConsultaParametros { get; set; } = string.Empty;

    [ObservableProperty] public partial string CodigoParametro { get; set; } = string.Empty;
    [ObservableProperty] public partial string ValorParametroTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string UnidadParametro { get; set; } = string.Empty;
    [ObservableProperty] public partial string VigenteDesdeParametro { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenArticuloParametro))]
    public partial string ArticuloParametroId { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenParametroSuperior))]
    public partial string ParametroSuperiorId { get; set; } = string.Empty;

    [ObservableProperty] public partial string SentidoValidacion { get; set; } = "Sin validación";

    // Tasa máxima, alivio y requisitos
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenSegmento))]
    public partial string SegmentoId { get; set; } = string.Empty;

    [ObservableProperty] public partial string TasaMaxTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string TasaMaxDesde { get; set; } = string.Empty;
    [ObservableProperty] public partial string TasaMaxNormaId { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenTasaMaxArticulo))]
    public partial string TasaMaxArticuloId { get; set; } = string.Empty;

    [ObservableProperty] public partial string AlivioNormaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string AlivioCodigoReporte { get; set; } = string.Empty;
    [ObservableProperty] public partial string AlivioDesde { get; set; } = string.Empty;
    [ObservableProperty] public partial string AlivioHasta { get; set; } = string.Empty;
    [ObservableProperty] public partial string AlivioReportarHasta { get; set; } = string.Empty;
    [ObservableProperty] public partial string AlivioTerritoriosTexto { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenReqGrupo))]
    public partial string ReqGrupoId { get; set; } = string.Empty;

    [ObservableProperty] public partial string ReqCargo { get; set; } = string.Empty;
    [ObservableProperty] public partial string ReqTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string ReqDesde { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenReqArticulo))]
    public partial string ReqArticuloId { get; set; } = string.Empty;

    // Feriados
    [ObservableProperty] public partial string FiltroAnioFeriados { get; set; } = string.Empty;
    [ObservableProperty] public partial bool SoloVigentesFeriados { get; set; } = true;
    [ObservableProperty] public partial string FechaReferenciaFeriados { get; set; } = string.Empty;
    [ObservableProperty] public partial string AvisoFeriados { get; private set; } = string.Empty;

    [ObservableProperty] public partial string FeriadoFecha { get; set; } = string.Empty;
    [ObservableProperty] public partial string FeriadoNombre { get; set; } = string.Empty;
    [ObservableProperty] public partial string FeriadoAmbito { get; set; } = "Nacional";
    [ObservableProperty] public partial string FeriadoDesde { get; set; } = string.Empty;
    [ObservableProperty] public partial string FeriadoHasta { get; set; } = string.Empty;
    [ObservableProperty] public partial string FeriadoNormaId { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenFeriadoAnterior))]
    public partial string FeriadoAnteriorId { get; set; } = string.Empty;

    [ObservableProperty] public partial string FechaCierreAnterior { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenBajaFeriado))]
    public partial string BajaFeriadoId { get; set; } = string.Empty;

    [ObservableProperty] public partial string BajaFeriadoHasta { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenOperacion { get; private set; } = string.Empty;

    public string ResumenArticuloParametro => FormatearResumen(ArticuloParametroId, "Sin artículo normativo vinculado. Usa Precargar desde sesión.", "Artículo normativo");
    public string ResumenParametroSuperior => FormatearResumen(ParametroSuperiorId, "Sin parámetro superior vinculado (opcional).", "Parámetro superior");
    public string ResumenSegmento => FormatearResumen(SegmentoId, "Sin segmento vinculado. Usa Precargar desde sesión.", "Segmento vinculado");
    public string ResumenTasaMaxArticulo => FormatearResumen(TasaMaxArticuloId, "Sin artículo específico vinculado (opcional).", "Artículo normativo");
    public string ResumenReqGrupo => FormatearResumen(ReqGrupoId, "Sin grupo de caja vinculado.", "Grupo de caja");
    public string ResumenReqArticulo => FormatearResumen(ReqArticuloId, "Sin artículo normativo vinculado. Usa Precargar desde sesión.", "Artículo normativo");
    public string ResumenFeriadoAnterior => TablaFeriados.Seleccionada is { } f && f.Id == FeriadoAnteriorId
        ? $"{f.C2} · {f.C1}" : "Solo para corregir: selecciona un feriado de la tabla.";
    public string ResumenBajaFeriado => TablaFeriados.Seleccionada is { } f && f.Id == BajaFeriadoId
        ? $"{f.C2} · {f.C1}" : "Selecciona un feriado de la tabla para darlo de baja.";

    private static string FormatearResumen(string valor, string vacio, string etiqueta) =>
        string.IsNullOrWhiteSpace(valor) ? vacio : $"{etiqueta} vinculado.";

    partial void OnTasaMaxNormaSeleccionadaChanged(OpcionNormaCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.NormaId) || string.IsNullOrWhiteSpace(TasaMaxNormaId)))
        {
            TasaMaxNormaId = value.NormaId;
        }

        AlCambiarNormaTasa(value);
    }

    /// <summary>Permite a las pantallas derivadas precargar datos dependientes de la norma de tasa seleccionada.</summary>
    protected virtual void AlCambiarNormaTasa(OpcionNormaCatalogo? norma)
    {
    }

    /// <summary>Permite a las pantallas derivadas recargar sus listados tras guardar una norma regulatoria.</summary>
    protected virtual Task RecargarTrasGuardarAsync(CancellationToken ct) => Task.CompletedTask;

    partial void OnAlivioNormaSeleccionadaChanged(OpcionNormaCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.NormaId) || string.IsNullOrWhiteSpace(AlivioNormaId)))
        {
            AlivioNormaId = value.NormaId;
        }
    }

    partial void OnFeriadoNormaSeleccionadaChanged(OpcionNormaCatalogo? value)
    {
        if (value is not null)
        {
            FeriadoNormaId = value.NormaId;
        }
    }

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        var op = Canal.Operativo;
        ParametroSuperiorId = op.UltimoParametroNormativoId ?? string.Empty;
        SegmentoId = op.UltimoSegmentoCreditoId ?? string.Empty;
        TasaMaxNormaId = AlivioNormaId = FeriadoNormaId = op.UltimaNormaId ?? string.Empty;
        ArticuloParametroId = TasaMaxArticuloId = ReqArticuloId = op.UltimoArticuloNormaId ?? string.Empty;
    }

    private void InvalidarParametros()
    {
        CancelarConsultaActiva(ConsultarParametrosCommand);
        TablaParametros.Limpiar();
    }

    private void InvalidarFeriados()
    {
        CancelarConsultaActiva(ConsultarFeriadosCommand);
        TablaFeriados.Limpiar();
    }

    protected override void AlCambiarUsuario()
    {
        Referencias.Limpiar();
        base.AlCambiarUsuario();
        CancelarConsultaActiva(ConsultarParametrosCommand, ConsultarFeriadosCommand);
    }

    protected override void AlLiberar()
    {
        Referencias.Limpiar();
        TablaFeriados.FilaSeleccionada -= SeleccionarFeriado;
        TablaParametrosInstitucionales.FilaSeleccionada -= SeleccionarParametroInstitucional;
        CancelarConsultaActiva(ConsultarParametrosCommand, ConsultarFeriadosCommand);
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        FiltroCodigo = FechaConsultaParametros = CodigoParametro = ValorParametroTexto = UnidadParametro =
            VigenteDesdeParametro = ArticuloParametroId = ParametroSuperiorId = SentidoValidacion =
            SegmentoId = TasaMaxTexto = TasaMaxDesde = TasaMaxNormaId = TasaMaxArticuloId =
            AlivioNormaId = AlivioCodigoReporte = AlivioDesde = AlivioHasta = AlivioReportarHasta = AlivioTerritoriosTexto =
            ReqGrupoId = ReqCargo = ReqTexto = ReqDesde = ReqArticuloId = FiltroAnioFeriados = FechaReferenciaFeriados =
            FeriadoFecha = FeriadoNombre = FeriadoDesde = FeriadoHasta = FeriadoNormaId = FeriadoAnteriorId =
            FechaCierreAnterior = BajaFeriadoId = BajaFeriadoHasta = AvisoFeriados = ResumenOperacion = string.Empty;
        FeriadoAmbito = "Nacional";
        SoloVigentesParametros = SoloVigentesFeriados = true;
        TasaMaxNormaSeleccionada = null;
        AlivioNormaSeleccionada = null;
        FeriadoNormaSeleccionada = NormasOpcionalesDisponibles.FirstOrDefault();
        TablaParametros.Limpiar();
        TablaFeriados.Limpiar();
        OnPropertyChanged(nameof(CantidadInstitucionales));
        OnPropertyChanged(nameof(CantidadNormativos));
        OnPropertyChanged(nameof(CantidadFeriados));
        _normasPorFeriado.Clear();
    }

    protected async Task CargarReferenciasYNormasAsync(bool cargarReferencias, CancellationToken ct)
    {
        if (UsuarioActualId is null)
        {
            return;
        }

        var version = VersionSesion;
        if (cargarReferencias)
        {
            await Referencias.RecargarAsync(ct);
            if (!EsSesionVigente(version) || ct.IsCancellationRequested)
            {
                return;
            }
        }

        var (normas, aviso) = await ConsultasRapidasCanal.ListarNormasAsync(Canal, Plazo(), ct);
        if (!EsSesionVigente(version) || ct.IsCancellationRequested)
        {
            return;
        }

        NormasDisponibles.Clear();
        NormasOpcionalesDisponibles.Clear();
        NormasOpcionalesDisponibles.Add(new OpcionNormaCatalogo(string.Empty, "Sin norma vinculada"));
        foreach (var norma in normas)
        {
            NormasDisponibles.Add(norma);
            NormasOpcionalesDisponibles.Add(norma);
        }

        TasaMaxNormaSeleccionada = !string.IsNullOrWhiteSpace(TasaMaxNormaId)
            ? NormasDisponibles.FirstOrDefault(x => string.Equals(x.NormaId, TasaMaxNormaId, StringComparison.OrdinalIgnoreCase))
            : NormasDisponibles.FirstOrDefault();

        AlivioNormaSeleccionada = !string.IsNullOrWhiteSpace(AlivioNormaId)
            ? NormasDisponibles.FirstOrDefault(x => string.Equals(x.NormaId, AlivioNormaId, StringComparison.OrdinalIgnoreCase))
            : NormasDisponibles.FirstOrDefault();

        FeriadoNormaSeleccionada = string.IsNullOrWhiteSpace(FeriadoNormaId)
            ? NormasOpcionalesDisponibles.FirstOrDefault()
            : NormasOpcionalesDisponibles.FirstOrDefault(x => string.Equals(x.NormaId, FeriadoNormaId, StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(aviso))
        {
            PublicarAviso(TipoNotificacion.Advertencia, aviso);
        }
    }

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        if (UsuarioActualId is null)
        {
            return;
        }

        var referenciasYNormas = CargarReferenciasYNormasAsync(cargarReferencias: true, ct);
        var consultaTask = ConsultarParametrosCommand.CanExecute(null) ? ConsultarParametrosCommand.ExecuteAsync(null) : Task.CompletedTask;
        await Task.WhenAll(referenciasYNormas, consultaTask);
    }

    [RelayCommand]
    private void AbrirModalParametroInstitucional()
    {
        if (!PuedeEscribir)
        {
            return;
        }

        AbrirModalFlotante(new FormularioParametroInstitucional(this), 680);
    }

    [RelayCommand]
    private void AbrirModalVersionarParametro()
    {
        if (!PuedeEscribir)
        {
            return;
        }

        AbrirModalFlotante(new FormularioVersionarParametro(this), 680);
    }

    [RelayCommand]
    private void AbrirModalFeriado()
    {
        if (!PuedeEscribir)
        {
            return;
        }

        MostrarSelectorAccionFeriado = true;
        AccionFeriado = TablaFeriados.Seleccionada?.Id is { Length: > 0 } ? "Corregir" : "Registrar";
        AbrirModalFlotante(new FormularioFeriado(this), 720);
    }

    [RelayCommand]
    private void AgregarFeriado()
    {
        if (!PuedeEscribir)
        {
            return;
        }

        FeriadoFecha = FeriadoNombre = FeriadoDesde = FeriadoHasta = FeriadoAnteriorId = FechaCierreAnterior = BajaFeriadoId = BajaFeriadoHasta = string.Empty;
        FeriadoAmbito = "Nacional";
        FeriadoNormaId = string.Empty;
        FeriadoNormaSeleccionada = NormasOpcionalesDisponibles.FirstOrDefault();
        TablaFeriados.Seleccionada = null;
        MostrarSelectorAccionFeriado = false;
        AccionFeriado = "Registrar";
        AbrirModalFlotante(new FormularioFeriado(this), 720);
    }

    [RelayCommand]
    private void EditarFeriadoFila(FilaTexto? fila)
    {
        if (!PuedeEscribir || fila is null)
        {
            return;
        }

        TablaFeriados.Seleccionada = fila;
        SeleccionarFeriado(fila);
        MostrarSelectorAccionFeriado = false;
        AccionFeriado = "Corregir";
        AbrirModalFlotante(new FormularioFeriado(this), 720);
    }

    [RelayCommand]
    private void BajaFeriadoFila(FilaTexto? fila)
    {
        if (!PuedeEscribir || fila is null)
        {
            return;
        }

        TablaFeriados.Seleccionada = fila;
        SeleccionarFeriado(fila);
        MostrarSelectorAccionFeriado = false;
        AccionFeriado = "Dar de baja";
        AbrirModalFlotante(new FormularioFeriado(this), 720);
    }
}

public sealed record FormularioParametroInstitucional(PantallaParametrosYFeriadosViewModel Pantalla);

public sealed record FormularioVersionarParametro(PantallaParametrosYFeriadosViewModel Pantalla);

public sealed record FormularioFeriado(PantallaParametrosYFeriadosViewModel Pantalla);
