using System.Collections.Frozen;
using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Regulacion;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Etiquetas de presentación; los códigos originales se conservan en las solicitudes.</summary>
public static class EtiquetasRegulacion
{
    private static readonly FrozenDictionary<string, string> Etiquetas = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["EXPRESO_CAJAS"] = "Expreso cajas",
        ["INTEGRACION_SFPS"] = "Integración SFPS",
        ["EN_GESTION"] = "En gestión",
        ["ABIERTA"] = "Abierta",
        ["CERRADA"] = "Cerrada",
        ["VIGENTE"] = "Vigente",
        ["DEROGADO"] = "Derogado",
        ["REFORMADO"] = "Reformado",
        ["CUENTA_POR_COBRAR"] = "Cuenta por cobrar",
        ["OTRO_ACTIVO"] = "Otro activo",
        ["BIEN_ADJUDICADO"] = "Bien adjudicado",
        ["DIAS_MORA"] = "Días de mora",
        ["REVISION_CARTERA"] = "Revisión de cartera",
        ["SEPS"] = "SEPS",
        ["RESOLUCION"] = "Resolución",
        ["CRITICO"] = "Crítico",
        ["CIERRE_DIARIO"] = "Cierre diario",
        ["CIERRE_MENSUAL"] = "Cierre mensual",
        ["BANDA_CALIFICACION"] = "Banda de calificación",
        ["POLITICA_PROVISION"] = "Política de provisión",
        ["REGLA_CUMPLIMIENTO"] = "Regla de cumplimiento",
        [""] = "Todos",
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    public static string Visible(string codigo) =>
        Etiquetas.TryGetValue(codigo, out var etiqueta) ? etiqueta : FormatosOperativos.HumanizarCodigo(codigo);
}

/// <summary>Opción legible con su código de contrato.</summary>
public sealed record OpcionRegulacion(string Codigo)
{
    public string Etiqueta => EtiquetasRegulacion.Visible(Codigo);
}

/// <summary>Formulario lateral para registrar normas y obligaciones normativas.</summary>
public sealed record FormularioRegistrarNorma(PantallaNormasYAlertasViewModel Pantalla);

/// <summary>Formulario modal para derogar un artículo normativo seleccionado.</summary>
public sealed record FormularioDerogarArticulo(PantallaNormasYAlertasViewModel Pantalla);

/// <summary>Registro de normas, derogación de artículos y gestión de alertas de cumplimiento.</summary>
public sealed partial class PantallaNormasYAlertasViewModel : PantallaOperativaViewModel, IPantalla
{
    private readonly Dictionary<string, string> _etiquetas = new(StringComparer.OrdinalIgnoreCase);
    private int _generacionArticulos;
    private bool _sincronizandoNorma;
    public PantallaNormasYAlertasViewModel(CanalServicio canal) : base(canal)
    {
        TablaNormas.FilaSeleccionada += SeleccionarFilaNorma;
        TablaArticulos.FilaSeleccionada += SeleccionarFilaArticulo;
        TablaAlertas.FilaSeleccionada += SeleccionarFilaAlerta;
    }

    private void SeleccionarFilaNorma(FilaTexto fila)
    {
        if (fila.Id is not { Length: > 0 } id)
        {
            return;
        }

        _sincronizandoNorma = true;
        try
        {
            FiltroNormaId = id;
            Canal.Operativo.UltimaNormaId = id;
            FiltroNormaSeleccionada = SeleccionarNorma(id);
        }
        finally
        {
            _sincronizandoNorma = false;
        }

        if (UsuarioActualId is not null && !Ocupado)
        {
            _ = CargarArticulosDeNormaAsync(id, CancellationToken.None);
        }
    }

    private void SeleccionarFilaArticulo(FilaTexto fila)
    {
        if (fila.Id is { Length: > 0 } id)
        {
            DerogarArticuloId = id;
            Canal.Operativo.UltimoArticuloNormaId = id;
        }
    }

    private void SeleccionarFilaAlerta(FilaTexto fila)
    {
        if (fila.Id is { Length: > 0 } id)
        {
            AlertaCumplimientoId = id;
            Canal.Operativo.UltimaAlertaCumplimientoId = id;
        }
    }

    /// <inheritdoc />
    public string Titulo => "Normas y alertas de cumplimiento";

    /// <inheritdoc />
    public string Modulo => "Sistema";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.RegistrarNormaYObligaciones, CatalogoPermisos.AtenderAlertasDeCumplimiento];


    private ServicioNormasYParametros.ServicioNormasYParametrosClient Cliente =>
        Canal.Cliente<ServicioNormasYParametros.ServicioNormasYParametrosClient>();

    public IReadOnlyList<OpcionRegulacion> EstadosAlerta { get; } = [new(""), new("ABIERTA"), new("EN_GESTION"), new("CERRADA")];

    public TablaTextoViewModel TablaNormas { get; } = new("NÚMERO", "TÍTULO", "TIPO", "VIGENTE DESDE", "HASTA");
    public TablaTextoViewModel TablaArticulos { get; } = new("ARTÍCULO", "RESUMEN", "ESTADO", "ÁMBITO", "DEROGACIÓN");
    public TablaTextoViewModel TablaObligaciones { get; } = new("CÓDIGO", "PERIODICIDAD", "DÍA / PLAZO", "FORMATO", "NORMA");
    public TablaTextoViewModel TablaAlertas { get; } = new("REGLA", "CORTE", "MEDIDO / LÍMITE", "ESTADO", "RESULTADO");
    public ObservableCollection<OpcionNormaCatalogo> NormasDisponibles { get; } = [];
    public ObservableCollection<OpcionUsuarioCatalogo> UsuariosDisponibles { get; } = [];

    [ObservableProperty] public partial OpcionNormaCatalogo? FiltroNormaSeleccionada { get; set; }
    [ObservableProperty] public partial OpcionNormaCatalogo? DerogarNormaSeleccionada { get; set; }
    [ObservableProperty] public partial OpcionNormaCatalogo? NormaSuperiorSeleccionada { get; set; }
    [ObservableProperty] public partial OpcionUsuarioCatalogo? FiltroResponsableSeleccionado { get; set; }
    [ObservableProperty] public partial OpcionUsuarioCatalogo? ResponsableSeleccionado { get; set; }

    // Consulta normas
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenFiltroEnte))]
    public partial string FiltroEnteId { get; set; } = string.Empty;

    [ObservableProperty] public partial string FiltroNormaId { get; set; } = string.Empty;
    [ObservableProperty] public partial bool SoloNormasVigentes { get; set; } = true;
    [ObservableProperty] public partial string FechaReferenciaNormas { get; set; } = string.Empty;

    // Registrar norma
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenEnte))]
    public partial string EnteId { get; set; } = string.Empty;

    [ObservableProperty] public partial string NivelJerarquicoTexto { get; set; } = "3";
    [ObservableProperty] public partial string TipoNorma { get; set; } = "RESOLUCION";
    [ObservableProperty] public partial string NormaSuperiorId { get; set; } = string.Empty;
    [ObservableProperty] public partial string UbicacionCodificacion { get; set; } = string.Empty;
    [ObservableProperty] public partial string NumeroNorma { get; set; } = string.Empty;
    [ObservableProperty] public partial string TituloNorma { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaExpedicion { get; set; } = string.Empty;
    [ObservableProperty] public partial string VigenteDesde { get; set; } = string.Empty;
    [ObservableProperty] public partial string VigenteHasta { get; set; } = string.Empty;
    [ObservableProperty] public partial string RegistroOficial { get; set; } = string.Empty;
    [ObservableProperty] public partial string UrlFuente { get; set; } = string.Empty;
    [ObservableProperty] public partial string ArticulosTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string DerogacionesTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string ConflictosTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string ObligacionesTexto { get; set; } = string.Empty;

    // Derogar artículo
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenDerogarArticulo))]
    public partial string DerogarArticuloId { get; set; } = string.Empty;

    [ObservableProperty] public partial string FechaDerogacion { get; set; } = string.Empty;
    [ObservableProperty] public partial string DerogarNormaId { get; set; } = string.Empty;

    // Alertas cumplimiento
    [ObservableProperty] public partial string FiltroEstadoAlerta { get; set; } = string.Empty;
    [ObservableProperty] public partial string FiltroResponsableAlertaId { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenFiltroReglaAlerta))]
    public partial string FiltroReglaAlertaId { get; set; } = string.Empty;

    [ObservableProperty] public partial string LimiteAlertasTexto { get; set; } = "50";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenAlertaCumplimiento))]
    public partial string AlertaCumplimientoId { get; set; } = string.Empty;

    [ObservableProperty] public partial string ResponsableId { get; set; } = string.Empty;
    [ObservableProperty] public partial string AccionCorrectiva { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenEvidenciaArchivo))]
    public partial string EvidenciaArchivoId { get; set; } = string.Empty;

    [ObservableProperty] public partial string JustificacionCierre { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenNormasAlertas { get; private set; } = string.Empty;

    public string ResumenFiltroEnte => FormatearResumenOpcional(
        FiltroEnteId,
        "Todos los entes reguladores (opcional).",
        "Ente regulador filtrado");

    public string ResumenEnte => FormatearResumenOpcional(
        EnteId,
        "Sin ente regulador vinculado.",
        "Ente regulador vinculado");

    public string ResumenDerogarArticulo => FormatearResumenOpcional(
        DerogarArticuloId,
        "Sin artículo seleccionado. Elige un artículo de la tabla o usa Precargar desde sesión.",
        "Artículo seleccionado");

    public string ResumenFiltroReglaAlerta => FormatearResumenOpcional(
        FiltroReglaAlertaId,
        "Todas las reglas de cumplimiento (opcional).",
        "Regla filtrada");

    public string ResumenAlertaCumplimiento => FormatearResumenOpcional(
        AlertaCumplimientoId,
        "Sin alerta seleccionada. Elige una alerta de la tabla o usa Precargar desde sesión.",
        "Alerta seleccionada");

    public string ResumenEvidenciaArchivo => FormatearResumenOpcional(
        EvidenciaArchivoId,
        "Sin archivo de evidencia adjunto (opcional).",
        "Archivo de evidencia vinculado");

    private string FormatearResumenOpcional(string valor, string mensajeVacio, string etiqueta) =>
        string.IsNullOrWhiteSpace(valor)
            ? mensajeVacio
            : $"{etiqueta}: {_etiquetas.GetValueOrDefault(valor.Trim(), "referencia seleccionada")}.";

    partial void OnFiltroNormaSeleccionadaChanged(OpcionNormaCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.NormaId) || string.IsNullOrWhiteSpace(FiltroNormaId)))
        {
            FiltroNormaId = value.NormaId;
            if (!_sincronizandoNorma && !string.IsNullOrWhiteSpace(value.NormaId) && UsuarioActualId is not null && !Ocupado)
            {
                _ = CargarArticulosDeNormaAsync(value.NormaId, CancellationToken.None);
            }
        }
    }

    partial void OnDerogarNormaSeleccionadaChanged(OpcionNormaCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.NormaId) || string.IsNullOrWhiteSpace(DerogarNormaId)))
        {
            DerogarNormaId = value.NormaId;
        }
    }

    partial void OnNormaSuperiorSeleccionadaChanged(OpcionNormaCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.NormaId) || string.IsNullOrWhiteSpace(NormaSuperiorId)))
        {
            NormaSuperiorId = value.NormaId;
        }
    }

    partial void OnFiltroResponsableSeleccionadoChanged(OpcionUsuarioCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.UsuarioId) || string.IsNullOrWhiteSpace(FiltroResponsableAlertaId)))
        {
            FiltroResponsableAlertaId = value.UsuarioId;
        }
    }

    partial void OnResponsableSeleccionadoChanged(OpcionUsuarioCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.UsuarioId) || string.IsNullOrWhiteSpace(ResponsableId)))
        {
            ResponsableId = value.UsuarioId;
        }
    }

    private OpcionNormaCatalogo? SeleccionarNorma(string normaId) =>
        string.IsNullOrWhiteSpace(normaId)
            ? NormasDisponibles.FirstOrDefault()
            : NormasDisponibles.FirstOrDefault(x => string.Equals(x.NormaId, normaId, StringComparison.OrdinalIgnoreCase));

    private OpcionUsuarioCatalogo? SeleccionarUsuario(string usuarioId) =>
        string.IsNullOrWhiteSpace(usuarioId)
            ? UsuariosDisponibles.FirstOrDefault()
            : UsuariosDisponibles.FirstOrDefault(x => string.Equals(x.UsuarioId, usuarioId, StringComparison.OrdinalIgnoreCase));

    [RelayCommand]
    private void AbrirRegistrarNorma()
    {
        if (PuedeEditar)
        {
            AbrirDrawerFlotante(new FormularioRegistrarNorma(this));
        }
    }

    [RelayCommand]
    private void AbrirDerogarArticulo(FilaTexto? fila)
    {
        if (!PuedeEditar || fila?.Id is not { Length: > 0 } id)
        {
            return;
        }

        TablaArticulos.Seleccionada = fila;
        DerogarArticuloId = id;
        Canal.Operativo.UltimoArticuloNormaId = id;
        DerogarNormaId = string.Empty;
        DerogarNormaSeleccionada = NormasDisponibles.FirstOrDefault();
        OnPropertyChanged(nameof(ResumenDerogarArticulo));
        AbrirModalFlotante(new FormularioDerogarArticulo(this), 620);
    }

    private async Task CargarArticulosDeNormaAsync(string normaId, CancellationToken ct)
    {
        if (!FormatosOperativos.TryParseUuid(normaId, out var norma)
            || !FormatosOperativos.TryParseFechaIsoOpcional(FechaReferenciaNormas, out var fecha))
        {
            return;
        }

        var generacion = ++_generacionArticulos;
        var version = VersionSesion;
        try
        {
            using var llamada = Cliente.ConsultarNormasYObligacionesAsync(
                new ConsultarNormasYObligacionesSolicitud
                {
                    NormaId = norma.ToString("D"),
                    SoloVigentes = SoloNormasVigentes,
                    FechaReferencia = fecha,
                },
                deadline: Plazo(),
                cancellationToken: ct);
            var r = await llamada.ResponseAsync;
            if (ct.IsCancellationRequested || generacion != _generacionArticulos || !EsSesionVigente(version))
            {
                return;
            }

            if (!r.Exito)
            {
                if (r.Error?.Codigo is "E-SEG-SESION" or "E-SEG-SESION-VENCIDA")
                {
                    NotificarErrorSesion(r.Error.Codigo);
                }

                return;
            }

            foreach (var n in r.Normas)
            {
                _etiquetas[n.NormaId] = $"{n.Numero} · {n.Titulo}";
            }

            foreach (var a in r.Articulos)
            {
                _etiquetas[a.ArticuloId] = $"Artículo {a.Numero} · {a.TextoResumen}";
            }

            TablaArticulos.Cargar(r.Articulos.Select(a => new FilaTexto(
                a.Numero,
                a.TextoResumen,
                EtiquetasRegulacion.Visible(a.EstadoVigencia),
                EtiquetasRegulacion.Visible(a.Ambito),
                FechaVisible.Formatear(a.FechaDerogacion),
                a.ArticuloId)));
            TablaObligaciones.Cargar(r.Obligaciones.Select(o => new FilaTexto(
                o.Codigo,
                o.Periodicidad,
                o.HasDiaLimite ? $"Día {o.DiaLimite}" : $"{o.PlazoDiasEvento} d",
                o.Formato,
                _etiquetas.GetValueOrDefault(o.NormaId, "Norma vinculada"),
                o.ObligacionId)));
            if (r.Articulos.FirstOrDefault() is { } art)
            {
                Canal.Operativo.UltimoArticuloNormaId = art.ArticuloId;
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Grpc.Core.RpcException ex)
        {
            var codigo = ex.Trailers.GetValue("codigo-error");
            if (codigo is "E-SEG-SESION" or "E-SEG-SESION-VENCIDA")
            {
                NotificarErrorSesion(codigo);
            }
        }
    }

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        var op = Canal.Operativo;
        FiltroNormaId = NormaSuperiorId = op.UltimaNormaId ?? string.Empty;
        DerogarArticuloId = op.UltimoArticuloNormaId ?? string.Empty;
        AlertaCumplimientoId = op.UltimaAlertaCumplimientoId ?? string.Empty;
    }

    [RelayCommand]
    private Task ConsultarNormasAsync(CancellationToken ct)
    {
        if (!FormatosOperativos.TryParseUuidOpcional(FiltroEnteId, out var ente)
            || !FormatosOperativos.TryParseUuidOpcional(FiltroNormaId, out var norma)
            || !FormatosOperativos.TryParseFechaIsoOpcional(FechaReferenciaNormas, out var fecha))
        {
            AvisarError("Verifique identificador opcionales de ente/norma y la fecha de referencia (DD/MM/AAAA).");
            return Task.CompletedTask;
        }

        return LeerAsync(
            token => Cliente.ConsultarNormasYObligacionesAsync(
                new ConsultarNormasYObligacionesSolicitud
                {
                    EnteId = ente,
                    NormaId = norma,
                    SoloVigentes = SoloNormasVigentes,
                    FechaReferencia = fecha,
                },
                deadline: Plazo(),
                cancellationToken: token),
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                foreach (var n in r.Normas)
                {
                    _etiquetas[n.NormaId] = $"{n.Numero} · {n.Titulo}";
                }

                foreach (var a in r.Articulos)
                {
                    _etiquetas[a.ArticuloId] = $"Artículo {a.Numero} · {a.TextoResumen}";
                }

                TablaNormas.Cargar(r.Normas.Select(n => new FilaTexto(
                    n.Numero,
                    n.Titulo,
                    EtiquetasRegulacion.Visible(n.TipoNorma),
                    FechaVisible.Formatear(n.VigenteDesde),
                    FechaVisible.Formatear(n.VigenteHasta),
                    n.NormaId)));
                TablaArticulos.Cargar(r.Articulos.Select(a => new FilaTexto(
                    a.Numero,
                    a.TextoResumen,
                    EtiquetasRegulacion.Visible(a.EstadoVigencia),
                    EtiquetasRegulacion.Visible(a.Ambito),
                    FechaVisible.Formatear(a.FechaDerogacion),
                    a.ArticuloId)));
                TablaObligaciones.Cargar(r.Obligaciones.Select(o => new FilaTexto(
                    o.Codigo,
                    o.Periodicidad,
                    o.HasDiaLimite ? $"Día {o.DiaLimite}" : $"{o.PlazoDiasEvento} d",
                    o.Formato,
                    _etiquetas.GetValueOrDefault(o.NormaId, "Norma vinculada"),
                    o.ObligacionId)));
                if (r.Normas.FirstOrDefault() is { } primera && string.IsNullOrWhiteSpace(FiltroNormaId))
                {
                    Canal.Operativo.UltimaNormaId = primera.NormaId;
                }

                if (r.Articulos.FirstOrDefault() is { } art)
                {
                    Canal.Operativo.UltimoArticuloNormaId = art.ArticuloId;
                }

                AvisarExito($"Normas: {r.Normas.Count} · Artículos: {r.Articulos.Count} · Obligaciones: {r.Obligaciones.Count}.");
            },
            "No se pudieron consultar las normas y obligaciones.",
            ct,
            LimpiarConsultaNormas);
    }

    [RelayCommand]
    private async Task RegistrarNormaAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(EnteId, out var ente)
            || !FormatosOperativos.TryParseEntero(NivelJerarquicoTexto, 1, 10, out var nivel)
            || string.IsNullOrWhiteSpace(TipoNorma)
            || !FormatosOperativos.TryParseUuidOpcional(NormaSuperiorId, out var superior)
            || string.IsNullOrWhiteSpace(NumeroNorma)
            || string.IsNullOrWhiteSpace(TituloNorma)
            || !FormatosOperativos.TryParseFechaIso(FechaExpedicion, out var exp)
            || !FormatosOperativos.TryParseFechaIso(VigenteDesde, out var desde)
            || !FormatosOperativos.TryParseFechaIsoOpcional(VigenteHasta, out var hasta)
            || !TryParsearArticulos(ArticulosTexto, out var articulos)
            || !TryParsearDerogaciones(DerogacionesTexto, out var derogaciones)
            || !TryParsearConflictos(ConflictosTexto, out var conflictos)
            || !TryParsearObligaciones(ObligacionesTexto, out var obligaciones))
        {
            AvisarError("Verifique ente regulador, nivel jerárquico, número, título, fechas (DD/MM/AAAA) y listas opcionales.");
            return;
        }

        var solicitud = new RegistrarNormaYObligacionesSolicitud
        {
            EnteId = ente.ToString("D"),
            NivelJerarquico = nivel,
            TipoNorma = TipoNorma.Trim(),
            NormaSuperiorId = superior,
            UbicacionCodificacion = UbicacionCodificacion.Trim(),
            Numero = NumeroNorma.Trim(),
            Titulo = TituloNorma.Trim(),
            FechaExpedicion = exp,
            VigenteDesde = desde,
            VigenteHasta = hasta,
            RegistroOficial = RegistroOficial.Trim(),
            UrlFuente = UrlFuente.Trim(),
        };
        solicitud.Articulos.AddRange(articulos);
        solicitud.Derogaciones.AddRange(derogaciones);
        solicitud.Conflictos.AddRange(conflictos);
        solicitud.Obligaciones.AddRange(obligaciones);

        await EscribirAsync(
            "D12.RegistrarNormaYObligaciones",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.RegistrarNormaYObligacionesAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito && r.Norma is not null ? null : ErrorPorDefecto(r.Error, "No se pudo registrar la norma."),
            r =>
            {
                Canal.Operativo.UltimaNormaId = r.Norma.NormaId;
                FiltroNormaId = r.Norma.NormaId;
                if (r.Articulos.FirstOrDefault() is { } primero)
                {
                    Canal.Operativo.UltimoArticuloNormaId = primero.ArticuloId;
                    DerogarArticuloId = primero.ArticuloId;
                }

                _etiquetas[r.Norma.NormaId] = $"{r.Norma.Numero} · {r.Norma.Titulo}";
                ResumenNormasAlertas = $"Norma {r.Norma.Numero} · {r.Articulos.Count} artículo(s) · {r.Obligaciones.Count} obligación(es).";
                CerrarFormularioFlotanteAlExito();
                AvisarExito("Norma y obligaciones registradas.");
            },
            ct);
    }

    [RelayCommand]
    private void SolicitarDerogacion()
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(DerogarArticuloId, out var articulo)
            || !FormatosOperativos.TryParseFechaIso(FechaDerogacion, out var fecha)
            || !FormatosOperativos.TryParseUuidOpcional(DerogarNormaId, out var normaDerogatoria))
        {
            AvisarError("Verifique identificador del artículo, fecha de derogación (DD/MM/AAAA) y norma derogatoria opcional.");
            return;
        }

        var solicitud = new DerogarArticuloNormaSolicitud
        {
            ArticuloId = articulo.ToString("D"),
            FechaDerogacion = fecha,
            NormaDerogatoriaId = normaDerogatoria,
        };

        var normaSeleccionada = DerogarNormaId;
        CerrarFormularioFlotanteAlExito();
        Confirmar(
            "Derogar artículo normativo",
            $"Se marcará como derogado {ResumenDerogarArticulo} desde {FechaVisible.Formatear(fecha)}.",
            "Derogar artículo",
            ct => DerogarNormaId != normaSeleccionada || !string.Equals(DerogarArticuloId, solicitud.ArticuloId, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(DerogarNormaId, solicitud.NormaDerogatoriaId, StringComparison.OrdinalIgnoreCase)
                ? RechazarSeleccionCambiada()
                : EscribirAsync(
                "D12.DerogarArticuloNorma",
                (id, token) =>
                {
                    solicitud.ComandoId = id;
                    return Cliente.DerogarArticuloNormaAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                },
                static r => r.Exito && r.Articulo is not null ? null : ErrorPorDefecto(r.Error, "No se pudo derogar el artículo."),
                r =>
                {
                    ResumenNormasAlertas = $"Artículo {r.Articulo.Numero} en estado {EtiquetasRegulacion.Visible(r.Articulo.EstadoVigencia)}.";
                    AvisarExito("Artículo derogado.");
                    CerrarFormularioFlotanteAlExito();
                },
                ct));
    }

    [RelayCommand]
    private Task ConsultarAlertasAsync(CancellationToken ct)
    {
        if (!FormatosOperativos.TryParseUuidOpcional(FiltroResponsableAlertaId, out var resp)
            || !FormatosOperativos.TryParseUuidOpcional(FiltroReglaAlertaId, out var regla)
            || !FormatosOperativos.TryParseEntero(LimiteAlertasTexto, 1, 500, out var limite))
        {
            AvisarError("Verifique identificador opcionales de responsable/regla y el límite (1-500).");
            return Task.CompletedTask;
        }

        return LeerAsync(
            token => Cliente.ConsultarAlertasCumplimientoAsync(
                new ConsultarAlertasCumplimientoSolicitud
                {
                    Estado = FiltroEstadoAlerta,
                    ResponsableId = resp,
                    ReglaId = regla,
                    Limite = limite,
                },
                deadline: Plazo(),
                cancellationToken: token),
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                foreach (var a in r.Alertas)
                {
                    _etiquetas[a.AlertaCumplimientoId] = $"{a.CodigoRegla} · {FechaVisible.Formatear(a.FechaCorteEvaluacion)}";
                }

                TablaAlertas.Cargar(r.Alertas.Select(a => new FilaTexto(
                    a.CodigoRegla,
                    FechaVisible.Formatear(a.FechaCorteEvaluacion),
                    $"{a.ValorMedido} / {a.ValorLimite}",
                    EtiquetasRegulacion.Visible(a.Estado),
                    EtiquetasRegulacion.Visible(a.ResultadoUltimaEvaluacion),
                    a.AlertaCumplimientoId)));
                if (r.Alertas.FirstOrDefault() is { } primera && string.IsNullOrWhiteSpace(AlertaCumplimientoId))
                {
                    AlertaCumplimientoId = primera.AlertaCumplimientoId;
                    Canal.Operativo.UltimaAlertaCumplimientoId = primera.AlertaCumplimientoId;
                }

                AvisarExito($"Se encontraron {r.Alertas.Count} alerta(s) de cumplimiento.");
            },
            "No se pudieron consultar las alertas de cumplimiento.",
            ct,
            TablaAlertas.Limpiar);
    }

    [RelayCommand]
    private async Task GestionarAlertaAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(AlertaCumplimientoId, out var alerta)
            || !FormatosOperativos.TryParseUuid(ResponsableId, out var responsable)
            || ResponsableSeleccionado is null
            || !string.Equals(ResponsableSeleccionado.UsuarioId, ResponsableId, StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(AccionCorrectiva)
            || !FormatosOperativos.TryParseUuidOpcional(EvidenciaArchivoId, out var evidencia))
        {
            AvisarError("Verifique identificador de alerta, identificador de responsable y acción correctiva.");
            return;
        }

        var solicitud = new GestionarAlertaCumplimientoSolicitud
        {
            AlertaCumplimientoId = alerta.ToString("D"),
            ResponsableId = responsable.ToString("D"),
            AccionCorrectiva = AccionCorrectiva.Trim(),
            EvidenciaArchivoId = evidencia,
        };

        await EscribirAsync(
            "D12.GestionarAlertaCumplimiento",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.GestionarAlertaCumplimientoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito && r.Alerta is not null ? null : ErrorPorDefecto(r.Error, "No se pudo gestionar la alerta."),
            r =>
            {
                Canal.Operativo.UltimaAlertaCumplimientoId = r.Alerta.AlertaCumplimientoId;
                ResumenNormasAlertas = $"Alerta {r.Alerta.CodigoRegla} en estado {EtiquetasRegulacion.Visible(r.Alerta.Estado)}.";
                AvisarExito("Gestión de alerta registrada.");
            },
            ct);
    }

    [RelayCommand]
    private void SolicitarCierreAlerta()
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(AlertaCumplimientoId, out var alerta)
            || string.IsNullOrWhiteSpace(JustificacionCierre)
            || !FormatosOperativos.TryParseUuidOpcional(EvidenciaArchivoId, out var evidencia))
        {
            AvisarError("Verifique identificador de alerta y justificación de cierre.");
            return;
        }

        var solicitud = new CerrarAlertaCumplimientoSolicitud
        {
            AlertaCumplimientoId = alerta.ToString("D"),
            JustificacionCierre = JustificacionCierre.Trim(),
            EvidenciaArchivoId = evidencia,
        };

        Confirmar(
            "Cerrar alerta de cumplimiento",
            $"Se cerrará {ResumenAlertaCumplimiento} verificando el cumplimiento normativo.",
            "Cerrar alerta",
            ct => !string.Equals(AlertaCumplimientoId, solicitud.AlertaCumplimientoId, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(EvidenciaArchivoId.Trim(), solicitud.EvidenciaArchivoId, StringComparison.OrdinalIgnoreCase)
                ? RechazarSeleccionCambiada()
                : EscribirAsync(
                "D12.CerrarAlertaCumplimiento",
                (id, token) =>
                {
                    solicitud.ComandoId = id;
                    return Cliente.CerrarAlertaCumplimientoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                },
                static r => r.Exito && r.Alerta is not null ? null : ErrorPorDefecto(r.Error, "No se pudo cerrar la alerta."),
                r =>
                {
                    ResumenNormasAlertas = $"Alerta {r.Alerta.CodigoRegla} cerrada ({r.Alerta.Estado}).";
                    AvisarExito("Alerta de cumplimiento cerrada.");
                },
                ct));
    }

    private Task RechazarSeleccionCambiada()
    {
        AvisarError("La selección cambió. Revise los datos antes de continuar.");
        return Task.CompletedTask;
    }

    private static bool TryParsearArticulos(string texto, out List<ArticuloNormaDatos> lista)
    {
        lista = [];
        if (string.IsNullOrWhiteSpace(texto))
        {
            return true;
        }

        foreach (var linea in texto.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var partes = linea.Split('|', StringSplitOptions.TrimEntries);
            if (partes.Length < 2 || string.IsNullOrWhiteSpace(partes[0]) || string.IsNullOrWhiteSpace(partes[1]))
            {
                return false;
            }

            lista.Add(new ArticuloNormaDatos
            {
                Numero = partes[0],
                TextoResumen = partes[1],
                EstadoVigencia = "VIGENTE",
                Ambito = partes.Length >= 3 && !string.IsNullOrWhiteSpace(partes[2]) ? partes[2].ToUpperInvariant() : "EXPRESO_CAJAS",
            });
        }

        return true;
    }

    private static bool TryParsearDerogaciones(string texto, out List<DerogacionArticuloSolicitudDatos> lista)
    {
        lista = [];
        if (string.IsNullOrWhiteSpace(texto))
        {
            return true;
        }

        foreach (var linea in texto.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var partes = linea.Split('|', StringSplitOptions.TrimEntries);
            if (partes.Length != 2
                || !FormatosOperativos.TryParseUuid(partes[0], out var art)
                || !FormatosOperativos.TryParseFechaIso(partes[1], out var fecha))
            {
                return false;
            }

            lista.Add(new DerogacionArticuloSolicitudDatos
            {
                ArticuloId = art.ToString("D"),
                FechaDerogacion = fecha,
            });
        }

        return true;
    }

    private static bool TryParsearConflictos(string texto, out List<ConflictoNormativoDatos> lista)
    {
        lista = [];
        if (string.IsNullOrWhiteSpace(texto))
        {
            return true;
        }

        foreach (var linea in texto.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var partes = linea.Split('|', StringSplitOptions.TrimEntries);
            if (partes.Length != 8
                || !FormatosOperativos.TryParseUuid(partes[0], out var na)
                || !FormatosOperativos.TryParseUuid(partes[1], out var nb)
                || !FormatosOperativos.TryParseUuid(partes[4], out var np)
                || !FormatosOperativos.TryParseFechaIso(partes[6], out var fa))
            {
                return false;
            }

            lista.Add(new ConflictoNormativoDatos
            {
                NormaAId = na.ToString("D"),
                NormaBId = nb.ToString("D"),
                Materia = partes[2],
                Criterio = partes[3].ToUpperInvariant(),
                NormaPrevaleceId = np.ToString("D"),
                Fundamento = partes[5],
                FechaAnalisis = fa,
                AnalizadoPor = partes[7],
            });
        }

        return true;
    }

    private static bool TryParsearObligaciones(string texto, out List<ObligacionReporteDatos> lista)
    {
        lista = [];
        if (string.IsNullOrWhiteSpace(texto))
        {
            return true;
        }

        foreach (var linea in texto.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var partes = linea.Split('|', StringSplitOptions.TrimEntries);
            if (partes.Length != 7
                || !FormatosOperativos.TryParseUuid(partes[0], out var ente)
                || !FormatosOperativos.TryParseUuidOpcional(partes[1], out var est)
                || !FormatosOperativos.TryParseEntero(partes[5], 0, 365, out var plazo))
            {
                return false;
            }

            var item = new ObligacionReporteDatos
            {
                EnteId = ente.ToString("D"),
                EstructuraId = est,
                Codigo = partes[2],
                Periodicidad = partes[3].ToUpperInvariant(),
                PlazoDiasEvento = plazo,
                Formato = partes[6].ToUpperInvariant(),
            };
            if (!string.IsNullOrWhiteSpace(partes[4]))
            {
                if (!FormatosOperativos.TryParseEntero(partes[4], 1, 31, out var dia))
                {
                    return false;
                }

                item.DiaLimite = dia;
            }

            lista.Add(item);
        }

        return true;
    }

    private void LimpiarConsultaNormas()
    {
        TablaNormas.Limpiar();
        TablaArticulos.Limpiar();
        TablaObligaciones.Limpiar();
    }

    partial void OnFiltroEnteIdChanged(string value) => InvalidarNormas();
    partial void OnFiltroNormaIdChanged(string value)
    {
        if (!_sincronizandoNorma)
        {
            InvalidarNormas();
        }
    }
    partial void OnFechaReferenciaNormasChanged(string value) => InvalidarNormas();
    partial void OnFiltroEstadoAlertaChanged(string value) => InvalidarAlertas();
    partial void OnFiltroResponsableAlertaIdChanged(string value) => InvalidarAlertas();
    partial void OnFiltroReglaAlertaIdChanged(string value) => InvalidarAlertas();

    private void InvalidarNormas()
    {
        CancelarConsultaActiva(ConsultarNormasCommand);
        TablaNormas.Limpiar();
        TablaArticulos.Limpiar();
        TablaObligaciones.Limpiar();
    }

    private void InvalidarAlertas()
    {
        CancelarConsultaActiva(ConsultarAlertasCommand);
        TablaAlertas.Limpiar();
    }

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        _generacionArticulos++;
        _etiquetas.Clear();
        CancelarConsultaActiva(ConsultarNormasCommand, ConsultarAlertasCommand);
    }

    protected override void AlLiberar()
    {
        _generacionArticulos++;
        TablaNormas.FilaSeleccionada -= SeleccionarFilaNorma;
        TablaArticulos.FilaSeleccionada -= SeleccionarFilaArticulo;
        TablaAlertas.FilaSeleccionada -= SeleccionarFilaAlerta;
        CancelarConsultaActiva(ConsultarNormasCommand, ConsultarAlertasCommand);
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        FiltroEnteId = FiltroNormaId = FechaReferenciaNormas = EnteId = NormaSuperiorId = UbicacionCodificacion =
            NumeroNorma = TituloNorma = FechaExpedicion = VigenteDesde = VigenteHasta = RegistroOficial = UrlFuente =
            ArticulosTexto = DerogacionesTexto = ConflictosTexto = ObligacionesTexto = DerogarArticuloId =
            FechaDerogacion = DerogarNormaId = FiltroEstadoAlerta = FiltroResponsableAlertaId = FiltroReglaAlertaId =
            AlertaCumplimientoId = ResponsableId = AccionCorrectiva = EvidenciaArchivoId = JustificacionCierre =
            ResumenNormasAlertas = string.Empty;
        NivelJerarquicoTexto = "3";
        TipoNorma = "RESOLUCION";
        LimiteAlertasTexto = "50";
        SoloNormasVigentes = true;
        FiltroNormaSeleccionada = NormasDisponibles.FirstOrDefault();
        DerogarNormaSeleccionada = NormasDisponibles.FirstOrDefault();
        NormaSuperiorSeleccionada = NormasDisponibles.FirstOrDefault();
        FiltroResponsableSeleccionado = UsuariosDisponibles.FirstOrDefault();
        ResponsableSeleccionado = UsuariosDisponibles.FirstOrDefault();
        LimpiarConsultaNormas();
        TablaAlertas.Limpiar();
    }

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        if (UsuarioActualId is null)
        {
            return;
        }

        var normasTask = ConsultasRapidasCanal.ListarNormasAsync(Canal, Plazo(), ct);
        var usuariosTask = ConsultasRapidasCanal.ListarUsuariosActivosAsync(Canal, Plazo(), ct);
        var consultaTask = ConsultarNormasCommand.CanExecute(null) ? ConsultarNormasCommand.ExecuteAsync(null) : Task.CompletedTask;
        await Task.WhenAll(normasTask, usuariosTask, consultaTask);

        var (normas, avisoNormas) = await normasTask;
        if (ct.IsCancellationRequested)
        {
            return;
        }

        NormasDisponibles.Clear();
        NormasDisponibles.Add(new OpcionNormaCatalogo(string.Empty, "Sin norma seleccionada"));
        foreach (var norma in normas)
        {
            NormasDisponibles.Add(norma);
        }

        foreach (var n in normas)
        {
            _etiquetas[n.NormaId] = n.Etiqueta;
        }

        FiltroNormaSeleccionada = SeleccionarNorma(FiltroNormaId);
        DerogarNormaSeleccionada = SeleccionarNorma(DerogarNormaId);
        NormaSuperiorSeleccionada = SeleccionarNorma(NormaSuperiorId);

        var (usuarios, avisoUsuarios) = await usuariosTask;
        if (ct.IsCancellationRequested)
        {
            return;
        }

        UsuariosDisponibles.Clear();
        UsuariosDisponibles.Add(new OpcionUsuarioCatalogo(string.Empty, "Sin responsable asignado"));
        foreach (var usuario in usuarios)
        {
            UsuariosDisponibles.Add(usuario);
        }

        foreach (var u in usuarios)
        {
            _etiquetas[u.UsuarioId] = u.Etiqueta;
        }

        FiltroResponsableSeleccionado = SeleccionarUsuario(FiltroResponsableAlertaId);
        ResponsableSeleccionado = SeleccionarUsuario(ResponsableId);

        var aviso = avisoNormas ?? avisoUsuarios;
        if (!string.IsNullOrWhiteSpace(aviso))
        {
            PublicarAviso(TipoNotificacion.Advertencia, aviso);
        }
    }
}
