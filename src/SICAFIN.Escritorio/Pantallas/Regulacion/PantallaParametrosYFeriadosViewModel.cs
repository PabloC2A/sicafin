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

    [RelayCommand]
    private Task LimpiarFiltroInstitucionalAsync(CancellationToken ct)
    {
        InstFiltroCodigo = string.Empty;
        return ConsultarParametrosInstitucionalesAsync(ct);
    }

    [RelayCommand]
    private Task ConsultarParametrosInstitucionalesAsync(CancellationToken ct) =>
        LeerAsync(
            token => ClienteSeguridad.ListarParametrosInstitucionalesAsync(
                new ListarParametrosInstitucionalesSolicitud
                {
                    Codigo = InstFiltroCodigo.Trim(),
                    Limite = 200,
                },
                deadline: Plazo(15),
                cancellationToken: token),
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                TablaParametrosInstitucionales.Cargar(r.Parametros.Select(p => new FilaTexto(
                    p.Codigo,
                    p.Valor.ToString(CultureInfo.InvariantCulture),
                    p.Unidad,
                    FechaVisible.Formatear(p.VigenteDesde),
                    string.IsNullOrEmpty(p.VigenteHasta) ? string.Empty : FechaVisible.Formatear(p.VigenteHasta),
                    p.ParametroInstitucionalId)));
                OnPropertyChanged(nameof(CantidadInstitucionales));
                AvisarExito($"Se consultaron {r.Parametros.Count} parámetros institucionales versionados.");
            },
            "No se pudieron consultar los parámetros institucionales.",
            ct);

    [RelayCommand]
    private Task RegistrarParametroInstitucionalAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(InstCodigoParametro) || string.IsNullOrWhiteSpace(InstUnidadParametro))
        {
            AvisarError("El código y la unidad del parámetro institucional son obligatorios.");
            return Task.CompletedTask;
        }

        if (!long.TryParse(InstValorParametroTexto.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var valor) || valor < 0)
        {
            AvisarError("El valor del parámetro institucional debe ser un entero mayor o igual a cero.");
            return Task.CompletedTask;
        }

        if (!DateOnly.TryParseExact(InstVigenteDesde.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
        {
            AvisarError("La fecha de inicio de vigencia debe tener formato yyyy-MM-dd.");
            return Task.CompletedTask;
        }

        if (!string.IsNullOrWhiteSpace(InstVigenteHasta)
            && !DateOnly.TryParseExact(InstVigenteHasta.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
        {
            AvisarError("La fecha de fin de vigencia debe tener formato yyyy-MM-dd.");
            return Task.CompletedTask;
        }

        return EscribirAsync(
            "institucion.registrar_parametro",
            (cmdId, token) => ClienteSeguridad.RegistrarParametroInstitucionalAsync(
                new RegistrarParametroInstitucionalSolicitud
                {
                    ComandoId = cmdId,
                    Codigo = InstCodigoParametro.Trim(),
                    Valor = valor,
                    Unidad = InstUnidadParametro.Trim(),
                    VigenteDesde = InstVigenteDesde.Trim(),
                    VigenteHasta = InstVigenteHasta.Trim(),
                    ReferenciaOrigen = InstReferenciaOrigen.Trim(),
                },
                deadline: Plazo(15),
                cancellationToken: token),
            static r => r.Exito ? null : r.Error,
            r =>
            {
                AvisarExito($"Parámetro institucional {r.Parametro?.Codigo ?? InstCodigoParametro} registrado con vigencia {InstVigenteDesde}.");
                CerrarFormularioFlotanteAlExito();
                _ = ConsultarParametrosInstitucionalesAsync(CancellationToken.None);
            },
            ct);
    }
    public ObservableCollection<OpcionNormaCatalogo> NormasDisponibles { get; } = [];
    public ObservableCollection<OpcionNormaCatalogo> NormasOpcionalesDisponibles { get; } = [];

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
    }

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

    [RelayCommand]
    private Task ConsultarParametrosAsync(CancellationToken ct)
    {
        if (!FormatosOperativos.TryParseFechaIsoOpcional(FechaConsultaParametros, out var fecha))
        {
            AvisarError("La fecha de consulta debe usar formato DD/MM/AAAA.");
            return Task.CompletedTask;
        }

        return LeerAsync(
            token => Cliente.ConsultarParametrosNormativosAsync(
                new ConsultarParametrosNormativosSolicitud
                {
                    Codigo = FiltroCodigo.Trim(),
                    SoloVigentes = SoloVigentesParametros,
                    FechaConsulta = fecha,
                },
                deadline: Plazo(),
                cancellationToken: token),
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                TablaParametros.Cargar(r.Parametros.Select(p => new FilaTexto(
                    p.Codigo,
                    p.Valor.ToString(CultureInfo.InvariantCulture),
                    p.Unidad,
                    FechaVisible.Formatear(p.VigenteDesde),
                    FechaVisible.Formatear(p.VigenteHasta),
                    p.ParametroId)));
                OnPropertyChanged(nameof(CantidadNormativos));
                if (r.Parametros.FirstOrDefault() is { } primero)
                {
                    Canal.Operativo.UltimoParametroNormativoId = primero.ParametroId;
                }

                AvisarExito($"Se encontraron {r.Parametros.Count} parámetro(s) normativo(s).");
            },
            "No se pudieron consultar los parámetros normativos.",
            ct,
            TablaParametros.Limpiar);
    }

    [RelayCommand]
    private async Task VersionarParametroAsync(CancellationToken ct)
    {
        if (!PuedeEscribir)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(CodigoParametro)
            || !FormatosOperativos.TryParseEnteroLargo(ValorParametroTexto, long.MinValue + 1, long.MaxValue, out var valor)
            || string.IsNullOrWhiteSpace(UnidadParametro)
            || !FormatosOperativos.TryParseFechaIso(VigenteDesdeParametro, out var desde)
            || !FormatosOperativos.TryParseUuid(ArticuloParametroId, out var articulo)
            || !FormatosOperativos.TryParseUuidOpcional(ParametroSuperiorId, out var superior))
        {
            AvisarError("Verifique código, valor entero, unidad, fecha vigente (DD/MM/AAAA) y identificador de artículo.");
            return;
        }

        var solicitud = new VersionarParametroNormativoSolicitud
        {
            Codigo = CodigoParametro.Trim(),
            Valor = valor,
            Unidad = UnidadParametro.Trim(),
            VigenteDesde = desde,
            ArticuloId = articulo.ToString("D"),
            ParametroSuperiorId = superior,
            SentidoValidacion = SentidoValidacion switch
            {
                "Máximo" => "MAXIMO",
                "Mínimo" => "MINIMO",
                _ => string.Empty,
            },
        };

        await EscribirAsync(
            "D12.VersionarParametroNormativo",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.VersionarParametroNormativoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito && r.Parametro is not null ? null : ErrorPorDefecto(r.Error, "No se pudo versionar el parámetro normativo."),
            r =>
            {
                Canal.Operativo.UltimoParametroNormativoId = r.Parametro.ParametroId;
                ResumenOperacion = $"Parámetro {r.Parametro.Codigo} = {r.Parametro.Valor} {r.Parametro.Unidad} desde {FechaVisible.Formatear(r.Parametro.VigenteDesde)}.";
                AvisarExito("Parámetro normativo versionado.");
                CerrarFormularioFlotanteAlExito();
            },
            ct);
    }

    [RelayCommand]
    private async Task FijarTasaMaximaAsync(CancellationToken ct)
    {
        if (!PuedeEscribir)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(SegmentoId, out var segmento)
            || !FormatosOperativos.TryParsePorcentajeMillonesimas(TasaMaxTexto, out var tasa)
            || !FormatosOperativos.TryParseFechaIso(TasaMaxDesde, out var desde)
            || !FormatosOperativos.TryParseUuid(TasaMaxNormaId, out var norma)
            || !FormatosOperativos.TryParseUuidOpcional(TasaMaxArticuloId, out var articulo))
        {
            AvisarError("Verifique identificador segmento, tasa (%), fecha (DD/MM/AAAA) y identificador norma.");
            return;
        }

        var solicitud = new FijarTasaMaximaSegmentoSolicitud
        {
            SegmentoId = segmento.ToString("D"),
            TasaEfectivaMaximaMillonesimas = tasa,
            VigenteDesde = desde,
            NormaId = norma.ToString("D"),
            ArticuloId = articulo,
        };

        await EscribirAsync(
            "D12.FijarTasaMaximaSegmento",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.FijarTasaMaximaSegmentoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito && r.TasaMaxima is not null ? null : ErrorPorDefecto(r.Error, "No se pudo fijar la tasa máxima del segmento."),
            r =>
            {
                ResumenOperacion = $"Tasa máxima {FormatosOperativos.FormatearPorcentaje(r.TasaMaxima.TasaEfectivaMaximaMillonesimas)} para segmento {r.TasaMaxima.CodigoSegmento} desde {FechaVisible.Formatear(r.TasaMaxima.VigenteDesde)}.";
                AvisarExito("Tasa máxima fijada.");
            },
            ct);
    }

    [RelayCommand]
    private async Task RegistrarMedidaAlivioAsync(CancellationToken ct)
    {
        if (!PuedeEscribir)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(AlivioNormaId, out var norma)
            || string.IsNullOrWhiteSpace(AlivioCodigoReporte)
            || !FormatosOperativos.TryParseFechaIso(AlivioDesde, out var desde)
            || !FormatosOperativos.TryParseFechaIso(AlivioHasta, out var hasta)
            || !FormatosOperativos.TryParseFechaIso(AlivioReportarHasta, out var reportarHasta))
        {
            AvisarError("Verifique identificador de norma, código de reporte y fechas de la medida de alivio (DD/MM/AAAA).");
            return;
        }

        var solicitud = new RegistrarMedidaAlivioSolicitud
        {
            NormaId = norma.ToString("D"),
            CodigoReporte = AlivioCodigoReporte.Trim(),
            AplicableDesde = desde,
            AplicableHasta = hasta,
            ReportarHasta = reportarHasta,
        };
        if (!string.IsNullOrWhiteSpace(AlivioTerritoriosTexto))
        {
            foreach (var linea in AlivioTerritoriosTexto.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var partes = linea.Split('|', StringSplitOptions.TrimEntries);
                if (partes.Length != 3)
                {
                    AvisarError("Cada territorio de alivio debe usar formato: provincia_codigo|canton_codigo|parroquia_codigo");
                    return;
                }

                solicitud.Territorios.Add(new TerritorioAlivioDatos
                {
                    ProvinciaId = partes[0],
                    CantonId = partes[1],
                    ParroquiaId = partes[2],
                });
            }
        }

        await EscribirAsync(
            "D12.RegistrarMedidaAlivio",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.RegistrarMedidaAlivioAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito && r.Medida is not null ? null : ErrorPorDefecto(r.Error, "No se pudo registrar la medida de alivio."),
            r =>
            {
                ResumenOperacion = $"Medida de alivio {r.Medida.CodigoReporte} registrada ({r.Medida.AplicableDesde}..{r.Medida.AplicableHasta}).";
                AvisarExito("Medida de alivio registrada.");
            },
            ct);
    }

    [RelayCommand]
    private async Task VersionarRequisitoCargoAsync(CancellationToken ct)
    {
        if (!PuedeEscribir)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(ReqGrupoId, out var grupo)
            || string.IsNullOrWhiteSpace(ReqCargo)
            || string.IsNullOrWhiteSpace(ReqTexto)
            || !FormatosOperativos.TryParseFechaIso(ReqDesde, out var desde)
            || !FormatosOperativos.TryParseUuid(ReqArticuloId, out var articulo))
        {
            AvisarError("Verifique identificador de grupo, cargo, requisito, fecha (DD/MM/AAAA) y identificador de artículo.");
            return;
        }

        var solicitud = new VersionarRequisitoCargoSolicitud
        {
            GrupoId = grupo.ToString("D"),
            Cargo = ReqCargo.Trim(),
            Requisito = ReqTexto.Trim(),
            VigenteDesde = desde,
            ArticuloId = articulo.ToString("D"),
        };

        await EscribirAsync(
            "D12.VersionarRequisitoCargo",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.VersionarRequisitoCargoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito && r.Requisito is not null ? null : ErrorPorDefecto(r.Error, "No se pudo versionar el requisito de cargo."),
            r =>
            {
                ResumenOperacion = $"Requisito para {r.Requisito.Cargo} vigente desde {FechaVisible.Formatear(r.Requisito.VigenteDesde)}.";
                AvisarExito("Requisito de cargo versionado.");
            },
            ct);
    }

    [RelayCommand]
    private Task ConsultarFeriadosAsync(CancellationToken ct)
    {
        if (!FormatosOperativos.TryParseFechaIsoOpcional(FechaReferenciaFeriados, out var refFecha))
        {
            AvisarError("La fecha de referencia debe usar formato DD/MM/AAAA.");
            return Task.CompletedTask;
        }

        var solicitud = new ConsultarCalendarioFeriadosSolicitud
        {
            SoloVigentes = SoloVigentesFeriados,
            FechaReferencia = refFecha,
        };
        if (!string.IsNullOrWhiteSpace(FiltroAnioFeriados))
        {
            if (!FormatosOperativos.TryParseEntero(FiltroAnioFeriados, 2000, 2100, out var anio))
            {
                AvisarError("El año del calendario debe estar entre 2000 y 2100.");
                return Task.CompletedTask;
            }

            solicitud.Anio = anio;
        }

        return LeerAsync(
            token => Cliente.ConsultarCalendarioFeriadosAsync(solicitud, deadline: Plazo(), cancellationToken: token),
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                _normasPorFeriado.Clear();
                foreach (var f in r.Feriados)
                {
                    _normasPorFeriado[f.FeriadoId] = f.NormaId;
                }
                TablaFeriados.Cargar(r.Feriados.Select(f => new FilaTexto(
                    FechaVisible.Formatear(f.Fecha),
                    f.Nombre,
                    string.Equals(f.Ambito, "LOCAL", StringComparison.OrdinalIgnoreCase) ? "Local" : "Nacional",
                    FechaVisible.Formatear(f.VigenteDesde),
                    string.IsNullOrEmpty(f.VigenteHasta) ? "Sin término" : FechaVisible.Formatear(f.VigenteHasta),
                    f.FeriadoId)));
                FeriadoAnteriorId = BajaFeriadoId = string.Empty;
                OnPropertyChanged(nameof(CantidadFeriados));
                OnPropertyChanged(nameof(ResumenFeriadoAnterior));
                OnPropertyChanged(nameof(ResumenBajaFeriado));
                AvisoFeriados = r.RequiereAvisoAnioSiguiente ? r.MensajeAvisoAnioSiguiente : string.Empty;
                AvisarExito($"Se encontraron {r.Feriados.Count} feriado(s).");
            },
            "No se pudo consultar el calendario de feriados.",
            ct,
            TablaFeriados.Limpiar);
    }

    [RelayCommand]
    private async Task RegistrarFeriadoAsync(CancellationToken ct)
    {
        if (!PuedeEscribir)
        {
            return;
        }

        if (!FormatosOperativos.TryParseFechaIso(FeriadoFecha, out var fecha)
            || string.IsNullOrWhiteSpace(FeriadoNombre)
            || !FormatosOperativos.TryParseFechaIso(FeriadoDesde, out var desde)
            || !FormatosOperativos.TryParseFechaIsoOpcional(FeriadoHasta, out var hasta)
            || !FormatosOperativos.TryParseUuidOpcional(FeriadoNormaId, out var norma))
        {
            AvisarError("Verifique fecha del feriado, nombre, vigencia (DD/MM/AAAA) y norma opcional.");
            return;
        }

        var solicitud = new RegistrarFeriadoSolicitud
        {
            Fecha = fecha,
            Nombre = FeriadoNombre.Trim(),
            Ambito = FeriadoAmbito.ToUpperInvariant(),
            VigenteDesde = desde,
            VigenteHasta = hasta,
            NormaId = norma,
        };

        await EscribirAsync(
            "D12.RegistrarFeriado",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.RegistrarFeriadoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito && r.Feriado is not null ? null : ErrorPorDefecto(r.Error, "No se pudo registrar el feriado."),
            r =>
            {
                FeriadoAnteriorId = BajaFeriadoId = r.Feriado.FeriadoId;
                ResumenOperacion = $"Feriado {r.Feriado.Nombre} ({FechaVisible.Formatear(r.Feriado.Fecha)}) registrado.";
                AvisarExito("Feriado registrado.");
                CerrarFormularioFlotanteAlExito();
            },
            ct);

        if (TipoMensaje == TipoNotificacion.Exito && !ct.IsCancellationRequested)
        {
            await ConsultarFeriadosAsync(ct);
        }
    }

    [RelayCommand]
    private async Task CorregirFeriadoAsync(CancellationToken ct)
    {
        if (!PuedeEscribir)
        {
            return;
        }

        if (TablaFeriados.Seleccionada?.Id != FeriadoAnteriorId || string.IsNullOrWhiteSpace(FeriadoAnteriorId)
            || !FormatosOperativos.TryParseUuid(FeriadoAnteriorId, out var anterior)
            || !FormatosOperativos.TryParseFechaIso(FeriadoFecha, out var fecha)
            || string.IsNullOrWhiteSpace(FeriadoNombre)
            || !FormatosOperativos.TryParseFechaIso(FeriadoDesde, out var desde)
            || !FormatosOperativos.TryParseFechaIsoOpcional(FeriadoHasta, out var hasta)
            || !FormatosOperativos.TryParseUuidOpcional(FeriadoNormaId, out var norma)
            || !FormatosOperativos.TryParseFechaIso(FechaCierreAnterior, out var cierre))
        {
            AvisarError("Verifique identificador del feriado anterior, fecha de cierre anterior y nuevos datos (DD/MM/AAAA).");
            return;
        }

        var solicitud = new CorregirFeriadoSolicitud
        {
            FeriadoAnteriorId = anterior.ToString("D"),
            NuevaFecha = fecha,
            NuevoNombre = FeriadoNombre.Trim(),
            NuevoAmbito = FeriadoAmbito.ToUpperInvariant(),
            NuevoVigenteDesde = desde,
            NuevoVigenteHasta = hasta,
            NuevaNormaId = norma,
            FechaCierreAnterior = cierre,
        };

        string? idActualizado = null;
        await EscribirAsync(
            "D12.CorregirFeriado",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.CorregirFeriadoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito && r.Feriado is not null ? null : ErrorPorDefecto(r.Error, "No se pudo corregir el feriado."),
            r =>
            {
                idActualizado = FeriadoAnteriorId = BajaFeriadoId = r.Feriado.FeriadoId;
                ResumenOperacion = $"Feriado corregido: {r.Feriado.Nombre} ({FechaVisible.Formatear(r.Feriado.Fecha)}).";
                AvisarExito("Feriado corregido.");
                CerrarFormularioFlotanteAlExito();
            },
            ct);

        if (TipoMensaje == TipoNotificacion.Exito && !ct.IsCancellationRequested)
        {
            await ConsultarFeriadosAsync(ct);
            if (!string.IsNullOrEmpty(idActualizado))
            {
                var filaActualizada = TablaFeriados.Paginador.Elementos.FirstOrDefault(f => f.Id == idActualizado);
                if (filaActualizada is not null)
                {
                    TablaFeriados.Seleccionada = filaActualizada;
                }
            }
        }
    }

    [RelayCommand]
    private void SolicitarBajaFeriado()
    {
        if (!PuedeEscribir)
        {
            return;
        }

        if (TablaFeriados.Seleccionada?.Id != BajaFeriadoId || string.IsNullOrWhiteSpace(BajaFeriadoId)
            || !FormatosOperativos.TryParseUuid(BajaFeriadoId, out var feriado)
            || !FormatosOperativos.TryParseFechaIso(BajaFeriadoHasta, out var hasta))
        {
            AvisarError("Verifique identificador del feriado y fecha de baja (DD/MM/AAAA).");
            return;
        }

        var solicitud = new DarDeBajaFeriadoSolicitud
        {
            FeriadoId = feriado.ToString("D"),
            VigenteHasta = hasta,
        };

        var sesion = VersionSesion;
        CerrarFormularioFlotanteAlExito();
        Confirmar(
            "Dar de baja feriado",
            $"Se cerrará la vigencia del feriado {ResumenBajaFeriado} al {FechaVisible.Formatear(hasta)}.",
            "Dar de baja",
            async ct =>
            {
                if (!EsSesionVigente(sesion) || !PuedeEscribir || TablaFeriados.Seleccionada?.Id != solicitud.FeriadoId)
                {
                    return;
                }

                await EscribirAsync(
                    "D12.DarDeBajaFeriado",
                    (id, token) =>
                    {
                        solicitud.ComandoId = id;
                        return Cliente.DarDeBajaFeriadoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                    },
                    static r => r.Exito && r.Feriado is not null ? null : ErrorPorDefecto(r.Error, "No se pudo dar de baja el feriado."),
                    r =>
                    {
                        ResumenOperacion = $"Feriado {r.Feriado.Nombre} cerrado hasta {FechaVisible.Formatear(r.Feriado.VigenteHasta)}.";
                        AvisarExito("Feriado dado de baja.");
                    },
                    ct);

                if (TipoMensaje == TipoNotificacion.Exito && !ct.IsCancellationRequested)
                {
                    await ConsultarFeriadosAsync(ct);
                }
            });
    }

    partial void OnFiltroCodigoChanged(string value) => InvalidarParametros();
    partial void OnSoloVigentesParametrosChanged(bool value) => InvalidarParametros();
    partial void OnFiltroAnioFeriadosChanged(string value) => InvalidarFeriados();
    partial void OnSoloVigentesFeriadosChanged(bool value) => InvalidarFeriados();
    partial void OnFechaReferenciaFeriadosChanged(string value) => InvalidarFeriados();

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
