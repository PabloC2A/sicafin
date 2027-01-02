using System.Collections.Frozen;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Regulacion;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Formulario lateral para fijar políticas de riesgo o cumplimiento.</summary>
public sealed record FormularioFijarPoliticaRiesgo(PantallaPoliticasRiesgoViewModel Pantalla);

/// <summary>Bandas de calificación, políticas de provisión y reglas de cumplimiento normativo.</summary>
public sealed partial class PantallaPoliticasRiesgoViewModel : PantallaOperativaViewModel, IPantalla
{
    public CatalogoReferenciasRegulacion Referencias { get; }

    public PantallaPoliticasRiesgoViewModel(CanalServicio canal) : base(canal)
    {
        Referencias = new(canal, "SEGMENTOS", "MATRICES", "GRUPOS");
        Referencias.RecargaCompletada += () =>
        {
            FiltroSegmentoId = Referencias.ConservarSeleccion("SEGMENTOS", FiltroSegmentoId);
            BandaSegmentoId = Referencias.ConservarSeleccion("SEGMENTOS", BandaSegmentoId);
            FiltroMatrizId = Referencias.ConservarSeleccion("MATRICES", FiltroMatrizId);
            ProvMatrizId = Referencias.ConservarSeleccion("MATRICES", ProvMatrizId);
            FiltroGrupoId = Referencias.ConservarSeleccion("GRUPOS", FiltroGrupoId);
            ReglaGrupoId = Referencias.ConservarSeleccion("GRUPOS", ReglaGrupoId);
            OnPropertyChanged(nameof(FiltroSegmentoId));
            OnPropertyChanged(nameof(BandaSegmentoId));
            OnPropertyChanged(nameof(FiltroMatrizId));
            OnPropertyChanged(nameof(ProvMatrizId));
            OnPropertyChanged(nameof(FiltroGrupoId));
            OnPropertyChanged(nameof(ReglaGrupoId));
        };
        TablaBandas.FilaSeleccionada += SeleccionarBanda;
    }

    private void SeleccionarBanda(FilaTexto fila)
    {
        if (fila.Id is { Length: > 0 } id)
        {
            ProvMatrizId = id;
            Canal.Operativo.UltimaMatrizCalificacionId = id;
        }
    }

    /// <inheritdoc />
    public string Titulo => "Políticas de riesgo y cumplimiento";

    /// <inheritdoc />
    public string Modulo => "Sistema";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.FijarPoliticasDeRiesgoYCumplimiento];


    private ServicioNormasYParametros.ServicioNormasYParametrosClient Cliente =>
        Canal.Cliente<ServicioNormasYParametros.ServicioNormasYParametrosClient>();

    private static OpcionRegulacion[] Opciones(params string[] codigos) => codigos.Select(c => new OpcionRegulacion(c)).ToArray();
    public IReadOnlyList<OpcionRegulacion> TiposElemento { get; } = Opciones("BANDA_CALIFICACION", "POLITICA_PROVISION", "REGLA_CUMPLIMIENTO");
    public IReadOnlyList<OpcionRegulacion> TiposActivo { get; } = Opciones("", "CARTERA", "CUENTA_POR_COBRAR", "OTRO_ACTIVO", "INVERSION", "BIEN_ADJUDICADO");
    public IReadOnlyList<OpcionRegulacion> ActivosBanda { get; } = Opciones("CARTERA", "CUENTA_POR_COBRAR", "OTRO_ACTIVO", "INVERSION", "BIEN_ADJUDICADO");
    public IReadOnlyList<OpcionRegulacion> MetodosCalificacion { get; } = Opciones("DIAS_MORA", "CUALITATIVO", "DOCEAVOS");
    public IReadOnlyList<OpcionRegulacion> TiposControl { get; } = Opciones("PREVENTIVO", "DETECTIVO");
    public IReadOnlyList<OpcionRegulacion> Momentos { get; } = Opciones("TRANSACCION", "CIERRE_DIARIO", "CIERRE_MENSUAL");
    public IReadOnlyList<OpcionRegulacion> Severidades { get; } = Opciones("BLOQUEO", "ALERTA");

    public TablaTextoViewModel TablaBandas { get; } = new("CATEGORÍA", "ACTIVO", "MÉTODO", "RANGO", "DESDE");
    public TablaTextoViewModel TablaProvisiones { get; } = new("POLÍTICA", "MATRIZ", "% PROVISIÓN", "DESDE", "HASTA");
    public TablaTextoViewModel TablaReglas { get; } = new("CÓDIGO", "DESCRIPCIÓN", "CONTROL", "MOMENTO", "SEVERIDAD");
    public ObservableCollection<OpcionResolucionOrganoCatalogo> ResolucionesDisponibles { get; } = [];

    [ObservableProperty] public partial OpcionResolucionOrganoCatalogo? ResolucionSeleccionada { get; set; }

    // Filtros
    [ObservableProperty] public partial string FiltroTipoActivo { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenFiltroSegmento))]
    public partial string FiltroSegmentoId { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenFiltroMatriz))]
    public partial string FiltroMatrizId { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenFiltroGrupo))]
    public partial string FiltroGrupoId { get; set; } = string.Empty;

    [ObservableProperty] public partial bool SoloVigentes { get; set; } = true;
    [ObservableProperty] public partial string FechaReferencia { get; set; } = string.Empty;

    // Elemento a fijar
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EsBanda), nameof(EsProvision), nameof(EsRegla))]
    public partial string TipoElemento { get; set; } = "BANDA_CALIFICACION";

    [ObservableProperty] public partial string ResolucionId { get; set; } = string.Empty;
    [ObservableProperty] public partial bool CerrarVersionAnterior { get; set; } = true;

    // Banda
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenBandaArticulo))]
    public partial string BandaArticuloId { get; set; } = string.Empty;

    [ObservableProperty] public partial string BandaTipoActivo { get; set; } = "CARTERA";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenBandaSegmento))]
    public partial string BandaSegmentoId { get; set; } = string.Empty;

    [ObservableProperty] public partial string BandaCategoria { get; set; } = string.Empty;
    [ObservableProperty] public partial string BandaMetodo { get; set; } = "DIAS_MORA";
    [ObservableProperty] public partial string BandaDiasDesdeTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string BandaDiasHastaTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string BandaPctMinTexto { get; set; } = "1";
    [ObservableProperty] public partial string BandaPctMaxTexto { get; set; } = "5";
    [ObservableProperty] public partial string BandaDesde { get; set; } = string.Empty;

    // Provisión
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenProvMatriz))]
    public partial string ProvMatrizId { get; set; } = string.Empty;

    [ObservableProperty] public partial string ProvPctTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string ProvDesde { get; set; } = string.Empty;

    // Regla
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenReglaArticulo))]
    public partial string ReglaArticuloId { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenReglaParametro))]
    public partial string ReglaParametroId { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenReglaGrupo))]
    public partial string ReglaGrupoId { get; set; } = string.Empty;

    [ObservableProperty] public partial string ReglaCodigo { get; set; } = string.Empty;
    [ObservableProperty] public partial string ReglaDescripcion { get; set; } = string.Empty;
    [ObservableProperty] public partial string ReglaTipoControl { get; set; } = "PREVENTIVO";
    [ObservableProperty] public partial string ReglaMomento { get; set; } = "TRANSACCION";
    [ObservableProperty] public partial string ReglaExpresion { get; set; } = string.Empty;
    [ObservableProperty] public partial string ReglaSeveridad { get; set; } = "BLOQUEO";

    [ObservableProperty] public partial string ResumenPolitica { get; private set; } = string.Empty;

    public string ResumenFiltroSegmento => FormatearResumen(FiltroSegmentoId, "Todos los segmentos (opcional).", "Segmento filtrado");
    public string ResumenFiltroMatriz => FormatearResumen(FiltroMatrizId, "Todas las matrices (opcional).", "Matriz filtrada");
    public string ResumenFiltroGrupo => FormatearResumen(FiltroGrupoId, "Todos los grupos de caja (opcional).", "Grupo filtrado");
    public string ResumenBandaArticulo => FormatearResumen(BandaArticuloId, "Sin artículo normativo vinculado.", "Artículo normativo");
    public string ResumenBandaSegmento => FormatearResumen(BandaSegmentoId, "Sin segmento vinculado (solo CARTERA).", "Segmento vinculado");
    public string ResumenProvMatriz => FormatearResumen(ProvMatrizId, "Sin banda seleccionada. Elige una banda de la tabla.", "Banda seleccionada");
    public string ResumenReglaArticulo => FormatearResumen(ReglaArticuloId, "Sin artículo normativo vinculado.", "Artículo normativo");
    public string ResumenReglaParametro => FormatearResumen(ReglaParametroId, "Sin parámetro vinculado (opcional).", "Parámetro vinculado");
    public string ResumenReglaGrupo => FormatearResumen(ReglaGrupoId, "Sin grupo de caja vinculado (opcional).", "Grupo vinculado");

    private static string FormatearResumen(string valor, string vacio, string etiqueta) =>
        string.IsNullOrWhiteSpace(valor) ? vacio : $"{etiqueta}: referencia seleccionada.";

    partial void OnResolucionSeleccionadaChanged(OpcionResolucionOrganoCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.ResolucionId) || string.IsNullOrWhiteSpace(ResolucionId)))
        {
            ResolucionId = value.ResolucionId;
        }
    }

    public bool EsBanda => TipoElemento == "BANDA_CALIFICACION";
    public bool EsProvision => TipoElemento == "POLITICA_PROVISION";
    public bool EsRegla => TipoElemento == "REGLA_CUMPLIMIENTO";

    [RelayCommand]
    private void AbrirFijarPolitica()
    {
        if (PuedeEditar)
        {
            AbrirDrawerFlotante(new FormularioFijarPoliticaRiesgo(this));
        }
    }

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        var op = Canal.Operativo;
        ResolucionId = op.UltimaResolucionOrganoId ?? string.Empty;
        FiltroSegmentoId = BandaSegmentoId = op.UltimoSegmentoCreditoId ?? string.Empty;
        FiltroMatrizId = ProvMatrizId = op.UltimaMatrizCalificacionId ?? string.Empty;
        BandaArticuloId = ReglaArticuloId = op.UltimoArticuloNormaId ?? string.Empty;
        ReglaParametroId = op.UltimoParametroNormativoId ?? string.Empty;
    }

    [RelayCommand]
    private Task ConsultarPoliticasAsync(CancellationToken ct)
    {
        if (!FormatosOperativos.TryParseUuidOpcional(FiltroSegmentoId, out var seg)
            || !FormatosOperativos.TryParseUuidOpcional(FiltroMatrizId, out var mat)
            || !FormatosOperativos.TryParseUuidOpcional(FiltroGrupoId, out var grp)
            || !FormatosOperativos.TryParseFechaIsoOpcional(FechaReferencia, out var fecha))
        {
            AvisarError("Verifique identificador opcionales de filtro y la fecha de referencia (DD/MM/AAAA).");
            return Task.CompletedTask;
        }

        return LeerAsync(
            token => Cliente.ConsultarPoliticasRiesgoCumplimientoAsync(
                new ConsultarPoliticasRiesgoCumplimientoSolicitud
                {
                    TipoActivo = FiltroTipoActivo,
                    SegmentoId = seg,
                    MatrizCalificacionId = mat,
                    GrupoId = grp,
                    SoloVigentes = SoloVigentes,
                    FechaReferencia = fecha,
                },
                deadline: Plazo(),
                cancellationToken: token),
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                TablaBandas.Cargar(r.BandasCalificacion.Select(b => new FilaTexto(
                    b.Categoria,
                    EtiquetasRegulacion.Visible(b.TipoActivo),
                    EtiquetasRegulacion.Visible(b.Metodo),
                    $"{FormatosOperativos.FormatearPorcentaje(b.PctMinimo)} - {FormatosOperativos.FormatearPorcentaje(b.PctMaximo)}",
                    FechaVisible.Formatear(b.VigenteDesde),
                    b.MatrizCalificacionId)));
                TablaProvisiones.Cargar(r.PoliticasProvision.Select(p => new FilaTexto(
                    $"Provisión · {FechaVisible.Formatear(p.VigenteDesde)}",
                    r.BandasCalificacion.FirstOrDefault(b => b.MatrizCalificacionId == p.MatrizCalificacionId)?.Categoria ?? "Banda vinculada",
                    FormatosOperativos.FormatearPorcentaje(p.PctProvision),
                    FechaVisible.Formatear(p.VigenteDesde),
                    FechaVisible.Formatear(p.VigenteHasta),
                    p.PoliticaProvisionId)));
                TablaReglas.Cargar(r.ReglasCumplimiento.Select(x => new FilaTexto(
                    x.Codigo,
                    x.Descripcion,
                    EtiquetasRegulacion.Visible(x.TipoControl),
                    EtiquetasRegulacion.Visible(x.Momento),
                    EtiquetasRegulacion.Visible(x.Severidad),
                    x.ReglaId)));
                if (r.BandasCalificacion.FirstOrDefault() is { } primera)
                {
                    Canal.Operativo.UltimaMatrizCalificacionId = primera.MatrizCalificacionId;
                }

                AvisarExito($"Consultadas {r.BandasCalificacion.Count} banda(s), {r.PoliticasProvision.Count} provisión(es) y {r.ReglasCumplimiento.Count} regla(s).");
            },
            "No se pudieron consultar las políticas de riesgo y cumplimiento.",
            ct,
            LimpiarConsulta);
    }

    private static readonly FrozenDictionary<string, IEstrategiaPoliticaRiesgo> EstrategiasPolitica =
        new Dictionary<string, IEstrategiaPoliticaRiesgo>(StringComparer.Ordinal)
        {
            ["BANDA_CALIFICACION"] = new EstrategiaBandaCalificacion(),
            ["POLITICA_PROVISION"] = new EstrategiaPoliticaProvision(),
            ["REGLA_CUMPLIMIENTO"] = new EstrategiaReglaCumplimiento(),
        }.ToFrozenDictionary(StringComparer.Ordinal);

    [RelayCommand]
    private async Task FijarPoliticaAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(ResolucionId, out var resolucion))
        {
            AvisarError("Ingrese el identificador de la resolución que aprueba la política.");
            return;
        }

        var resStr = resolucion.ToString("D");
        var solicitud = new FijarPoliticaRiesgoCumplimientoSolicitud
        {
            ResolucionId = resStr,
            CerrarVersionAnterior = CerrarVersionAnterior,
        };

        if (!EstrategiasPolitica.TryGetValue(TipoElemento, out var estrategia))
        {
            AvisarError("Seleccione un tipo de política válido.");
            return;
        }
        if (estrategia.Aplicar(this, resStr, solicitud) is { } errorValidacion)
        {
            AvisarError(errorValidacion);
            return;
        }

        await EscribirAsync(
            "D12.FijarPoliticaRiesgoCumplimiento",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.FijarPoliticaRiesgoCumplimientoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito && r.Politica is not null ? null : ErrorPorDefecto(r.Error, "No se pudo fijar la política."),
            r =>
            {
                if (r.Politica.BandaCalificacion is { } banda)
                {
                    Canal.Operativo.UltimaMatrizCalificacionId = banda.MatrizCalificacionId;
                    ProvMatrizId = banda.MatrizCalificacionId;
                }

                ResumenPolitica = $"Elemento registrado: {EtiquetasRegulacion.Visible(r.Politica.TipoElemento)}.";
                CerrarFormularioFlotanteAlExito();
                AvisarExito("Política de riesgo o cumplimiento fijada.");
            },
            ct);
    }

    private interface IEstrategiaPoliticaRiesgo
    {
        string? Aplicar(PantallaPoliticasRiesgoViewModel modelo, string resolucionId, FijarPoliticaRiesgoCumplimientoSolicitud solicitud);
    }

    private sealed class EstrategiaBandaCalificacion : IEstrategiaPoliticaRiesgo
    {
        public string? Aplicar(PantallaPoliticasRiesgoViewModel modelo, string resolucionId, FijarPoliticaRiesgoCumplimientoSolicitud solicitud)
        {
            if (!FormatosOperativos.TryParseUuid(modelo.BandaArticuloId, out var art)
                || !FormatosOperativos.TryParseUuidOpcional(modelo.BandaSegmentoId, out var seg)
                || string.IsNullOrWhiteSpace(modelo.BandaCategoria)
                || !FormatosOperativos.TryParsePorcentajeMillonesimas(modelo.BandaPctMinTexto, out var pctMin, permitirCero: true)
                || !FormatosOperativos.TryParsePorcentajeMillonesimas(modelo.BandaPctMaxTexto, out var pctMax, permitirCero: true)
                || !FormatosOperativos.TryParseFechaIso(modelo.BandaDesde, out var desde))
            {
                return "Verifique artículo, categoría, porcentajes y vigencia (DD/MM/AAAA) de la banda.";
            }

            var banda = new MatrizCalificacionDatos
            {
                ArticuloId = art.ToString("D"),
                TipoActivo = modelo.BandaTipoActivo,
                SegmentoId = modelo.BandaTipoActivo == "CARTERA" ? seg : string.Empty,
                Categoria = modelo.BandaCategoria.Trim(),
                Metodo = modelo.BandaMetodo,
                PctMinimo = pctMin,
                PctMaximo = pctMax,
                VigenteDesde = desde,
            };

            if (!string.IsNullOrWhiteSpace(modelo.BandaDiasDesdeTexto))
            {
                if (!FormatosOperativos.TryParseEntero(modelo.BandaDiasDesdeTexto, 0, 10_000, out var dd))
                {
                    return "Días desde debe ser un entero no negativo.";
                }

                banda.DiasDesde = dd;
            }

            if (!string.IsNullOrWhiteSpace(modelo.BandaDiasHastaTexto))
            {
                if (!FormatosOperativos.TryParseEntero(modelo.BandaDiasHastaTexto, 0, 10_000, out var dh))
                {
                    return "Días hasta debe ser un entero no negativo.";
                }

                banda.DiasHasta = dh;
            }

            solicitud.BandaCalificacion = banda;
            return null;
        }
    }

    private sealed class EstrategiaPoliticaProvision : IEstrategiaPoliticaRiesgo
    {
        public string? Aplicar(PantallaPoliticasRiesgoViewModel modelo, string resolucionId, FijarPoliticaRiesgoCumplimientoSolicitud solicitud)
        {
            if (!FormatosOperativos.TryParseUuid(modelo.ProvMatrizId, out var matriz)
                || !FormatosOperativos.TryParsePorcentajeMillonesimas(modelo.ProvPctTexto, out var pct)
                || !FormatosOperativos.TryParseFechaIso(modelo.ProvDesde, out var desde))
            {
                return "Verifique identificador de banda de calificación, porcentaje de provisión y fecha (DD/MM/AAAA).";
            }

            solicitud.PoliticaProvision = new PoliticaProvisionDatos
            {
                MatrizCalificacionId = matriz.ToString("D"),
                PctProvision = pct,
                ResolucionId = resolucionId,
                VigenteDesde = desde,
            };
            return null;
        }
    }

    private sealed class EstrategiaReglaCumplimiento : IEstrategiaPoliticaRiesgo
    {
        public string? Aplicar(PantallaPoliticasRiesgoViewModel modelo, string resolucionId, FijarPoliticaRiesgoCumplimientoSolicitud solicitud)
        {
            if (!FormatosOperativos.TryParseUuid(modelo.ReglaArticuloId, out var art)
                || !FormatosOperativos.TryParseUuidOpcional(modelo.ReglaParametroId, out var param)
                || !FormatosOperativos.TryParseUuidOpcional(modelo.ReglaGrupoId, out var grp)
                || string.IsNullOrWhiteSpace(modelo.ReglaCodigo)
                || string.IsNullOrWhiteSpace(modelo.ReglaDescripcion))
            {
                return "Verifique artículo, código y descripción de la regla de cumplimiento.";
            }

            solicitud.ReglaCumplimiento = new ReglaCumplimientoDatos
            {
                ArticuloId = art.ToString("D"),
                ParametroId = param,
                GrupoId = grp,
                Codigo = modelo.ReglaCodigo.Trim(),
                Descripcion = modelo.ReglaDescripcion.Trim(),
                TipoControl = modelo.ReglaTipoControl,
                Momento = modelo.ReglaMomento,
                Expresion = modelo.ReglaExpresion.Trim(),
                Severidad = modelo.ReglaSeveridad,
            };
            return null;
        }
    }

    private void LimpiarConsulta()
    {
        TablaBandas.Limpiar();
        TablaProvisiones.Limpiar();
        TablaReglas.Limpiar();
    }

    partial void OnFiltroTipoActivoChanged(string value) => InvalidarPoliticas();
    partial void OnFiltroSegmentoIdChanged(string value) => InvalidarPoliticas();
    partial void OnFiltroMatrizIdChanged(string value) => InvalidarPoliticas();
    partial void OnFiltroGrupoIdChanged(string value) => InvalidarPoliticas();
    partial void OnFechaReferenciaChanged(string value) => InvalidarPoliticas();
    partial void OnSoloVigentesChanged(bool value) => InvalidarPoliticas();

    private void InvalidarPoliticas()
    {
        CancelarConsultaActiva(ConsultarPoliticasCommand);
        TablaBandas.Limpiar();
        TablaProvisiones.Limpiar();
        TablaReglas.Limpiar();
    }

    protected override void AlCambiarUsuario()
    {
        Referencias.Limpiar();
        base.AlCambiarUsuario();
        CancelarConsultaActiva(ConsultarPoliticasCommand);
    }

    protected override void AlLiberar()
    {
        Referencias.Limpiar();
        TablaBandas.FilaSeleccionada -= SeleccionarBanda;
        CancelarConsultaActiva(ConsultarPoliticasCommand);
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        FiltroTipoActivo = FiltroSegmentoId = FiltroMatrizId = FiltroGrupoId = FechaReferencia = ResolucionId =
            BandaArticuloId = BandaSegmentoId = BandaCategoria = BandaDiasDesdeTexto = BandaDiasHastaTexto = BandaDesde =
            ProvMatrizId = ProvPctTexto = ProvDesde = ReglaArticuloId = ReglaParametroId = ReglaGrupoId = ReglaCodigo =
            ReglaDescripcion = ReglaExpresion = ResumenPolitica = string.Empty;
        TipoElemento = "BANDA_CALIFICACION";
        BandaTipoActivo = "CARTERA";
        BandaMetodo = "DIAS_MORA";
        BandaPctMinTexto = "1";
        BandaPctMaxTexto = "5";
        ReglaTipoControl = "PREVENTIVO";
        ReglaMomento = "TRANSACCION";
        ReglaSeveridad = "BLOQUEO";
        SoloVigentes = CerrarVersionAnterior = true;
        ResolucionSeleccionada = null;
        LimpiarConsulta();
    }

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        if (UsuarioActualId is null)
        {
            return;
        }

        var version = VersionSesion;
        await Referencias.RecargarAsync(ct);
        if (!EsSesionVigente(version) || ct.IsCancellationRequested)
        {
            return;
        }

        var organosTask = ConsultasRapidasCanal.ListarSesionesYResolucionesAsync(Canal, Plazo(), ct);
        var consultaTask = ConsultarPoliticasCommand.CanExecute(null) ? ConsultarPoliticasCommand.ExecuteAsync(null) : Task.CompletedTask;
        await Task.WhenAll(organosTask, consultaTask);

        var (_, resoluciones, aviso) = await organosTask;
        if (ct.IsCancellationRequested)
        {
            return;
        }

        ResolucionesDisponibles.Clear();
        foreach (var resolucion in resoluciones)
        {
            ResolucionesDisponibles.Add(resolucion);
        }

        ResolucionSeleccionada = !string.IsNullOrWhiteSpace(ResolucionId)
            ? ResolucionesDisponibles.FirstOrDefault(x => string.Equals(x.ResolucionId, ResolucionId, StringComparison.OrdinalIgnoreCase))
            : ResolucionesDisponibles.FirstOrDefault();

        if (!string.IsNullOrWhiteSpace(aviso))
        {
            PublicarAviso(TipoNotificacion.Advertencia, aviso);
        }
    }
}
