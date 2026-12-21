using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Regulacion;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Acción de ciclo de vida abierta desde una fila de productos de crédito.</summary>
public enum AccionGestionProductoCredito
{
    Activar,
    Suspender,
    Retirar,
}

/// <summary>Formulario lateral o modal para activar, suspender o retirar un producto de crédito.</summary>
public sealed record FormularioGestionProductoCredito(
    PantallaProductosCreditoViewModel Pantalla,
    AccionGestionProductoCredito Accion)
{
    public bool EsActivar => Accion == AccionGestionProductoCredito.Activar;
    public bool EsSuspender => Accion == AccionGestionProductoCredito.Suspender;
    public bool EsRetirar => Accion == AccionGestionProductoCredito.Retirar;

    public string Titulo => Accion switch
    {
        AccionGestionProductoCredito.Activar => "Activar producto de crédito",
        AccionGestionProductoCredito.Suspender => "Suspender producto de crédito",
        _ => "Retirar producto de crédito",
    };

    public string Subtitulo => Accion switch
    {
        AccionGestionProductoCredito.Activar => "Revise la resolución aprobatoria y complete la evaluación de riesgo si aplica.",
        AccionGestionProductoCredito.Suspender => "Indique la resolución que respalda la suspensión del producto.",
        _ => "Indique la resolución aprobatoria y, de corresponder, la fecha de fin de vigencia.",
    };
}

/// <summary>Formulario lateral para definir un producto de crédito.</summary>
public sealed record FormularioDefinirProductoCredito(PantallaProductosCreditoViewModel Pantalla);

/// <summary>Definición y ciclo de vida de productos de crédito y segmentos.</summary>
public sealed partial class PantallaProductosCreditoViewModel : PantallaOperativaViewModel, IPantalla
{
    public CatalogoReferenciasRegulacion Referencias { get; }

    public PantallaProductosCreditoViewModel(CanalServicio canal) : base(canal)
    {
        Referencias = new(canal, "SEGMENTOS");
        Referencias.RecargaCompletada += () =>
        {
            SegmentoId = Referencias.ConservarSeleccion("SEGMENTOS", SegmentoId);
            SegmentoSeleccionado = Referencias.Segmentos.FirstOrDefault(x => x.Id == SegmentoId);
            OnPropertyChanged(nameof(SegmentoId));
        };
    }

    public sealed record FilaProducto(string Id, string Codigo, string Nombre, string Metodo,
        string Tasa, string Montos, string Estado, string SegmentoId)
    {
        public string TipoEstado => Estado switch
        {
            "Activo" => "activa",
            "En evaluación" or "Suspendido" => "pendiente",
            _ => "inactiva",
        };

        public bool PermiteActivar => Estado is "En evaluación" or "Suspendido";
        public bool PermiteSuspender => Estado is "Activo";
        public bool PermiteRetirar => Estado is "Activo" or "Suspendido";
        public bool SinAcciones => !(PermiteActivar || PermiteSuspender || PermiteRetirar);
    }

    private List<FilaProducto> _productosFiltrados = [];
    public PaginadorLista<FilaProducto> PaginasProductos { get; } = new(8);

    [ObservableProperty] public partial string TextoBusqueda { get; set; } = string.Empty;

    partial void OnTextoBusquedaChanged(string value) => AplicarFiltroProductos();

    private void AplicarFiltroProductos()
    {
        var texto = TextoBusqueda.Trim();
        var visibles = texto.Length == 0
            ? _productosFiltrados
            : _productosFiltrados.Where(p =>
                p.Codigo.Contains(texto, StringComparison.OrdinalIgnoreCase)
                || p.Nombre.Contains(texto, StringComparison.OrdinalIgnoreCase)
                || p.Metodo.Contains(texto, StringComparison.OrdinalIgnoreCase)).ToList();
        PaginasProductos.RefrescarFuente(visibles);
    }

    [ObservableProperty] public partial FilaProducto? ProductoFilaSeleccionado { get; set; }

    [RelayCommand]
    private void AbrirActivarProducto(FilaProducto? fila)
    {
        if (!PuedeEscribir || fila is null || !fila.PermiteActivar)
        {
            return;
        }

        GestionarProducto(fila);
        AbrirDrawerFlotante(new FormularioGestionProductoCredito(this, AccionGestionProductoCredito.Activar));
    }

    [RelayCommand]
    private void AbrirSuspenderProducto(FilaProducto? fila)
    {
        if (!PuedeEscribir || fila is null || !fila.PermiteSuspender)
        {
            return;
        }

        GestionarProducto(fila);
        AbrirModalFlotante(new FormularioGestionProductoCredito(this, AccionGestionProductoCredito.Suspender), 540);
    }

    [RelayCommand]
    private void AbrirRetirarProducto(FilaProducto? fila)
    {
        if (!PuedeEscribir || fila is null || !fila.PermiteRetirar)
        {
            return;
        }

        GestionarProducto(fila);
        AbrirModalFlotante(new FormularioGestionProductoCredito(this, AccionGestionProductoCredito.Retirar), 540);
    }

    [RelayCommand]
    private void GestionarProducto(FilaProducto fila)
    {
        ProductoFilaSeleccionado = fila;
        ProductoGestionId = fila.Id;
        SegmentoId = fila.SegmentoId;
        Canal.Operativo.UltimoProductoCreditoId = fila.Id;
        Canal.Operativo.UltimoSegmentoCreditoId = fila.SegmentoId;
        OnPropertyChanged(nameof(PermiteActivarSeleccion));
        OnPropertyChanged(nameof(PermiteSuspenderSeleccion));
        OnPropertyChanged(nameof(PermiteRetirarSeleccion));
    }

    public bool PermiteActivarSeleccion => ProductoFilaSeleccionado?.PermiteActivar == true;
    public bool PermiteSuspenderSeleccion => ProductoFilaSeleccionado?.PermiteSuspender == true;
    public bool PermiteRetirarSeleccion => ProductoFilaSeleccionado?.PermiteRetirar == true;

    private static string EstadoVisible(string estado) => estado.ToUpperInvariant() switch
    {
        "ACTIVO" => "Activo",
        "SUSPENDIDO" => "Suspendido",
        "RETIRADO" => "Retirado",
        "EN_EVALUACION" => "En evaluación",
        _ => "Estado no reconocido"
    };

    private void LimpiarProductos()
    {
        _productosFiltrados.Clear();
        PaginasProductos.RefrescarFuente([]);
        ProductoFilaSeleccionado = null;
        OnPropertyChanged(nameof(PermiteActivarSeleccion));
        OnPropertyChanged(nameof(PermiteSuspenderSeleccion));
        OnPropertyChanged(nameof(PermiteRetirarSeleccion));
    }

    /// <inheritdoc />
    public string Titulo => "Productos de crédito";

    /// <inheritdoc />
    public string Modulo => "Productos";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.DefinirProductoDeCredito];


    private ServicioNormasYParametros.ServicioNormasYParametrosClient Cliente =>
        Canal.Cliente<ServicioNormasYParametros.ServicioNormasYParametrosClient>();

    private static string MetodoVisible(string metodo) => metodo.ToUpperInvariant() switch
    {
        "FRANCES" => "Francés",
        "ALEMAN" => "Alemán",
        _ => "Método no reconocido"
    };

    public sealed record OpcionCodigo(string Codigo, string Etiqueta);
    public IReadOnlyList<OpcionCodigo> MetodosAmortizacion { get; } =
        [new("FRANCES", "Francés"), new("ALEMAN", "Alemán")];
    public IReadOnlyList<OpcionCodigo> NivelesRiesgo { get; } =
        [new("BAJO", "Bajo"), new("MEDIO", "Medio"), new("ALTO", "Alto")];
    public OpcionCodigo? MetodoSeleccionado
    {
        get => MetodosAmortizacion.FirstOrDefault(x => x.Codigo == Metodo);
        set
        {
            if (value is not null)
            {
                Metodo = value.Codigo;
            }
        }
    }
    public OpcionCodigo? RiesgoSeleccionado
    {
        get => NivelesRiesgo.FirstOrDefault(x => x.Codigo == NivelRiesgo);
        set
        {
            if (value is not null)
            {
                NivelRiesgo = value.Codigo;
            }
        }
    }
    partial void OnMetodoChanged(string value) => OnPropertyChanged(nameof(MetodoSeleccionado));
    partial void OnNivelRiesgoChanged(string value) => OnPropertyChanged(nameof(RiesgoSeleccionado));

    public ObservableCollection<OpcionProductoCreditoCatalogo> ProductosDisponibles { get; } = [];
    public ObservableCollection<OpcionResolucionOrganoCatalogo> ResolucionesDisponibles { get; } = [];
    public ObservableCollection<OpcionNormaCatalogo> NormasDisponibles { get; } = [];

    [ObservableProperty] public partial OpcionProductoCreditoCatalogo? ProductoGestionSeleccionado { get; set; }
    [ObservableProperty] public partial OpcionResolucionOrganoCatalogo? GestionResolucionSeleccionada { get; set; }
    [ObservableProperty] public partial OpcionResolucionOrganoCatalogo? ResolucionDefinicionSeleccionada { get; set; }
    [ObservableProperty] public partial OpcionNormaCatalogo? NuevoSegmentoNormaSeleccionada { get; set; }
    [ObservableProperty] public partial OpcionReferenciaRegulacion? SegmentoSeleccionado { get; set; }

    partial void OnSegmentoSeleccionadoChanged(OpcionReferenciaRegulacion? value)
    {
        if (value is not null)
        {
            SegmentoId = value.Id;
        }
    }

    // Consulta
    [ObservableProperty] public partial bool SoloActivos { get; set; }

    // Definición
    [ObservableProperty] public partial string Codigo { get; set; } = string.Empty;
    [ObservableProperty] public partial string Nombre { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenSegmento))]
    public partial string SegmentoId { get; set; } = string.Empty;

    public string ResumenSegmento => string.IsNullOrWhiteSpace(SegmentoId)
        ? "Selecciona un producto del catálogo o crea un segmento nuevo."
        : "Segmento existente vinculado.";

    partial void OnProductoGestionSeleccionadoChanged(OpcionProductoCreditoCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.ProductoId) || string.IsNullOrWhiteSpace(ProductoGestionId)))
        {
            ProductoGestionId = value.ProductoId;
        }
    }

    partial void OnGestionResolucionSeleccionadaChanged(OpcionResolucionOrganoCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.ResolucionId) || string.IsNullOrWhiteSpace(GestionResolucionId)))
        {
            GestionResolucionId = value.ResolucionId;
        }
    }

    partial void OnResolucionDefinicionSeleccionadaChanged(OpcionResolucionOrganoCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.ResolucionId) || string.IsNullOrWhiteSpace(ResolucionId)))
        {
            ResolucionId = value.ResolucionId;
        }
    }

    partial void OnNuevoSegmentoNormaSeleccionadaChanged(OpcionNormaCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.NormaId) || string.IsNullOrWhiteSpace(NuevoSegmentoNormaId)))
        {
            NuevoSegmentoNormaId = value.NormaId;
        }
    }
    [ObservableProperty] public partial bool UsarNuevoSegmento { get; set; }
    [ObservableProperty] public partial string NuevoSegmentoCodigo { get; set; } = string.Empty;
    [ObservableProperty] public partial string NuevoSegmentoNombre { get; set; } = string.Empty;
    [ObservableProperty] public partial string NuevoSegmentoTasaMaxTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string NuevoSegmentoNormaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string NuevoSegmentoDesde { get; set; } = string.Empty;
    [ObservableProperty] public partial string Metodo { get; set; } = "FRANCES";
    [ObservableProperty] public partial string TasaNominalTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string MontoMinimoTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string MontoMaximoTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string PlazoMaxMesesTexto { get; set; } = "12";
    [ObservableProperty] public partial string PctEncajeTexto { get; set; } = "0";
    [ObservableProperty] public partial string GarantesRequeridosTexto { get; set; } = "0";
    [ObservableProperty] public partial string VigenteDesde { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResolucionId { get; set; } = string.Empty;
    [ObservableProperty] public partial bool ActivarAlDefinir { get; set; }
    [ObservableProperty] public partial string PerfilesTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string RequisitosDocTexto { get; set; } = string.Empty;

    // Evaluación de riesgo (para definir o activar)
    [ObservableProperty] public partial string RiesgosIdentificados { get; set; } = string.Empty;
    [ObservableProperty] public partial string NivelRiesgo { get; set; } = "BAJO";
    [ObservableProperty] public partial string ControlesRiesgo { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaEvaluacionRiesgo { get; set; } = string.Empty;

    // Ciclo de vida
    [ObservableProperty] public partial string ProductoGestionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string GestionResolucionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaRetiro { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenProducto { get; private set; } = string.Empty;

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        var op = Canal.Operativo;
        ProductoGestionId = op.UltimoProductoCreditoId ?? string.Empty;
        SegmentoId = op.UltimoSegmentoCreditoId ?? string.Empty;
        NuevoSegmentoNormaId = op.UltimaNormaId ?? string.Empty;
        ResolucionId = GestionResolucionId = op.UltimaResolucionOrganoId ?? string.Empty;
    }

    [RelayCommand]
    private Task ConsultarProductosAsync(CancellationToken ct) =>
        LeerAsync(
            token => Cliente.ConsultarProductosCreditoAsync(
                new ConsultarProductosCreditoSolicitud { SoloActivos = SoloActivos },
                deadline: Plazo(),
                cancellationToken: token),
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                _productosFiltrados = r.Productos.Select(p => new FilaProducto(
                    p.ProductoId, p.Codigo, p.Nombre, MetodoVisible(p.Metodo),
                    FormatosOperativos.FormatearPorcentaje(p.TasaNominalAnualMillonesimas),
                    $"{FormatosOperativos.FormatearDolares(p.MontoMinimoCentavos)} – {FormatosOperativos.FormatearDolares(p.MontoMaximoCentavos)}",
                    EstadoVisible(p.Estado), p.SegmentoId)).ToList();
                AplicarFiltroProductos();
                var actual = _productosFiltrados.FirstOrDefault(x => x.Id == ProductoGestionId);
                if (actual is not null)
                {
                    GestionarProducto(actual);
                }
                else
                {
                    ProductoFilaSeleccionado = null;
                    ProductoGestionId = string.Empty;
                    OnPropertyChanged(nameof(PermiteActivarSeleccion));
                    OnPropertyChanged(nameof(PermiteSuspenderSeleccion));
                    OnPropertyChanged(nameof(PermiteRetirarSeleccion));
                }

                AvisarExito($"Se encontraron {r.Productos.Count} producto(s) de crédito.");
            },
            "No se pudieron consultar los productos de crédito.",
            ct,
            LimpiarProductos);

    private bool TryConstruirEvaluacionRiesgo(string resolucionId, out EvaluacionRiesgoProductoDatos eval)
    {
        eval = new EvaluacionRiesgoProductoDatos();
        if (string.IsNullOrWhiteSpace(RiesgosIdentificados)
            || string.IsNullOrWhiteSpace(ControlesRiesgo)
            || !FormatosOperativos.TryParseFechaIso(FechaEvaluacionRiesgo, out var fecha))
        {
            AvisarError("Verifique riesgos identificados, controles y fecha de evaluación de riesgo (DD/MM/AAAA).");
            return false;
        }

        eval = new EvaluacionRiesgoProductoDatos
        {
            RiesgosIdentificados = RiesgosIdentificados.Trim(),
            NivelRiesgo = NivelRiesgo,
            Controles = ControlesRiesgo.Trim(),
            Fecha = fecha,
            ResolucionId = resolucionId,
        };
        return true;
    }

    [RelayCommand]
    private void AbrirDefinirProducto()
    {
        if (PuedeEditar)
        {
            AbrirDrawerFlotante(new FormularioDefinirProductoCredito(this));
        }
    }

    [RelayCommand]
    private async Task DefinirProductoAsync(CancellationToken ct)
    {
        if (!PuedeEscribir)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(Codigo)
            || string.IsNullOrWhiteSpace(Nombre)
            || !FormatosOperativos.TryParsePorcentajeMillonesimas(TasaNominalTexto, out var tasaNominal)
            || !FormatosOperativos.TryParseCentavos(MontoMinimoTexto, out var montoMin)
            || !FormatosOperativos.TryParseCentavos(MontoMaximoTexto, out var montoMax)
            || !FormatosOperativos.TryParseEntero(PlazoMaxMesesTexto, 1, 600, out var plazoMax)
            || !FormatosOperativos.TryParsePorcentajeMillonesimas(PctEncajeTexto, out var pctEncaje, permitirCero: true)
            || !FormatosOperativos.TryParseEntero(GarantesRequeridosTexto, 0, 20, out var garantes)
            || !FormatosOperativos.TryParseFechaIso(VigenteDesde, out var desde)
            || !FormatosOperativos.TryParseUuid(ResolucionId, out var resolucion))
        {
            AvisarError("Verifique código, nombre, tasa, montos, plazo, fecha vigente (DD/MM/AAAA) y identificador de resolución.");
            return;
        }

        var resStr = resolucion.ToString("D");
        var solicitud = new DefinirProductoCreditoSolicitud
        {
            Codigo = Codigo.Trim(),
            Nombre = Nombre.Trim(),
            Metodo = Metodo,
            TasaNominalAnualMillonesimas = tasaNominal,
            MontoMinimoCentavos = montoMin,
            MontoMaximoCentavos = montoMax,
            PlazoMaxMeses = plazoMax,
            PctEncajeMillonesimas = pctEncaje,
            GarantesRequeridos = garantes,
            VigenteDesde = desde,
            ResolucionId = resStr,
            ActivarAlDefinir = ActivarAlDefinir,
        };

        if (UsarNuevoSegmento)
        {
            if (string.IsNullOrWhiteSpace(NuevoSegmentoCodigo)
                || string.IsNullOrWhiteSpace(NuevoSegmentoNombre)
                || !FormatosOperativos.TryParseUuid(NuevoSegmentoNormaId, out var normaSeg)
                || !FormatosOperativos.TryParseFechaIso(NuevoSegmentoDesde, out var segDesde))
            {
                AvisarError("Verifique código, nombre, identificador de norma y fecha de inicio del nuevo segmento.");
                return;
            }

            var nuevoSeg = new NuevoSegmentoCreditoDatos
            {
                Codigo = NuevoSegmentoCodigo.Trim(),
                Nombre = NuevoSegmentoNombre.Trim(),
                NormaId = normaSeg.ToString("D"),
                VigenteDesde = segDesde,
            };
            if (!string.IsNullOrWhiteSpace(NuevoSegmentoTasaMaxTexto))
            {
                if (!FormatosOperativos.TryParsePorcentajeMillonesimas(NuevoSegmentoTasaMaxTexto, out var tasaMaxSeg))
                {
                    AvisarError("La tasa efectiva máxima del segmento no es válida.");
                    return;
                }

                nuevoSeg.TasaEfectivaMaximaMillonesimas = tasaMaxSeg;
            }

            solicitud.NuevoSegmento = nuevoSeg;
        }
        else
        {
            if (!FormatosOperativos.TryParseUuid(SegmentoId, out var seg))
            {
                AvisarError("Ingrese el identificador del segmento de crédito o marque crear nuevo segmento.");
                return;
            }

            solicitud.SegmentoId = seg.ToString("D");
        }

        if (!string.IsNullOrWhiteSpace(RiesgosIdentificados) || ActivarAlDefinir)
        {
            if (!TryConstruirEvaluacionRiesgo(resStr, out var eval))
            {
                return;
            }

            solicitud.EvaluacionRiesgo = eval;
        }

        if (!TryParsearPerfiles(PerfilesTexto, out var perfiles)
            || !TryParsearRequisitos(RequisitosDocTexto, out var reqs))
        {
            AvisarError("Revise el formato de perfiles de sujeto o requisitos documentales.");
            return;
        }

        solicitud.PerfilesSujeto.AddRange(perfiles);
        solicitud.RequisitosDocumentales.AddRange(reqs);

        await EscribirAsync(
            "D12.DefinirProductoCredito",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.DefinirProductoCreditoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito && r.Producto is not null ? null : ErrorPorDefecto(r.Error, "No se pudo definir el producto de crédito."),
            r =>
            {
                CerrarFormularioFlotanteAlExito();
                GuardarProducto(r.Producto, "Producto de crédito definido.");
            },
            ct);
    }

    [RelayCommand]
    private async Task ActivarProductoAsync(CancellationToken ct)
    {
        if (!PuedeEscribir || !PermiteActivarSeleccion)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(ProductoGestionId, out var prod)
            || !FormatosOperativos.TryParseUuid(GestionResolucionId, out var res))
        {
            AvisarError("Verifique identificador del producto y identificador de la resolución.");
            return;
        }

        var resStr = res.ToString("D");
        var solicitud = new ActivarProductoCreditoSolicitud
        {
            ProductoId = prod.ToString("D"),
            ResolucionId = resStr,
        };
        if (!string.IsNullOrWhiteSpace(RiesgosIdentificados))
        {
            if (!TryConstruirEvaluacionRiesgo(resStr, out var eval))
            {
                return;
            }

            solicitud.EvaluacionRiesgo = eval;
        }

        await EscribirAsync(
            "D12.ActivarProductoCredito",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.ActivarProductoCreditoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito && r.Producto is not null ? null : ErrorPorDefecto(r.Error, "No se pudo activar el producto."),
            r =>
            {
                CerrarFormularioFlotanteAlExito();
                GuardarProducto(r.Producto, "Producto de crédito activado.");
            },
            ct);
    }

    [RelayCommand]
    private void SolicitarSuspension()
    {
        if (!PuedeEscribir || !PermiteSuspenderSeleccion)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(ProductoGestionId, out var prod)
            || !FormatosOperativos.TryParseUuid(GestionResolucionId, out var res))
        {
            AvisarError("Verifique identificador del producto y identificador de la resolución.");
            return;
        }

        var solicitud = new SuspenderProductoCreditoSolicitud
        {
            ProductoId = prod.ToString("D"),
            ResolucionId = res.ToString("D"),
        };

        var sesion = VersionSesion;
        CerrarFormularioFlotanteAlExito();
        Confirmar(
            "Suspender producto de crédito",
            $"Se suspenderá {ProductoFilaSeleccionado?.Nombre ?? "el producto seleccionado"}.",
            "Suspender",
            ct => ContextoProductoVigente(prod, res, sesion, PermiteSuspenderSeleccion)
                ? EscribirAsync(
                "D12.SuspenderProductoCredito",
                (id, token) =>
                {
                    solicitud.ComandoId = id;
                    return Cliente.SuspenderProductoCreditoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                },
                static r => r.Exito && r.Producto is not null ? null : ErrorPorDefecto(r.Error, "No se pudo suspender el producto."),
                r => GuardarProducto(r.Producto, "Producto suspendido."),
                ct)
                : Task.CompletedTask);
    }

    [RelayCommand]
    private void SolicitarRetiro()
    {
        if (!PuedeEscribir || !PermiteRetirarSeleccion)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(ProductoGestionId, out var prod)
            || !FormatosOperativos.TryParseUuid(GestionResolucionId, out var res)
            || !FormatosOperativos.TryParseFechaIsoOpcional(FechaRetiro, out var hasta))
        {
            AvisarError("Verifique identificador del producto, resolución y fecha opcional de retiro (DD/MM/AAAA).");
            return;
        }

        var solicitud = new RetirarProductoCreditoSolicitud
        {
            ProductoId = prod.ToString("D"),
            ResolucionId = res.ToString("D"),
            VigenteHasta = hasta,
        };

        var sesion = VersionSesion;
        CerrarFormularioFlotanteAlExito();
        Confirmar(
            "Retirar producto de crédito",
            $"Se retirará definitivamente {ProductoFilaSeleccionado?.Nombre ?? "el producto seleccionado"}.",
            "Retirar producto",
            ct => ContextoProductoVigente(prod, res, sesion, PermiteRetirarSeleccion)
                ? EscribirAsync(
                "D12.RetirarProductoCredito",
                (id, token) =>
                {
                    solicitud.ComandoId = id;
                    return Cliente.RetirarProductoCreditoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                },
                static r => r.Exito && r.Producto is not null ? null : ErrorPorDefecto(r.Error, "No se pudo retirar el producto."),
                r => GuardarProducto(r.Producto, "Producto retirado."),
                ct)
                : Task.CompletedTask);
    }

    private void GuardarProducto(ProductoCreditoDatos p, string aviso)
    {
        Canal.Operativo.UltimoProductoCreditoId = p.ProductoId;
        Canal.Operativo.UltimoSegmentoCreditoId = p.SegmentoId;
        ProductoGestionId = p.ProductoId;
        SegmentoId = p.SegmentoId;
        var fila = new FilaProducto(p.ProductoId, p.Codigo, p.Nombre, MetodoVisible(p.Metodo),
            FormatosOperativos.FormatearPorcentaje(p.TasaNominalAnualMillonesimas),
            $"{FormatosOperativos.FormatearDolares(p.MontoMinimoCentavos)} – {FormatosOperativos.FormatearDolares(p.MontoMaximoCentavos)}",
            EstadoVisible(p.Estado), p.SegmentoId);
        var indice = _productosFiltrados.FindIndex(x => x.Id == p.ProductoId);
        if (indice >= 0)
        {
            _productosFiltrados[indice] = fila;
            AplicarFiltroProductos();
        }
        else
        {
            _productosFiltrados.Insert(0, fila);
            AplicarFiltroProductos();
        }
        GestionarProducto(fila);
        ResumenProducto = $"Producto {p.Codigo} · Estado {EstadoVisible(p.Estado)} · Segmento {p.CodigoSegmento} · Tasa {FormatosOperativos.FormatearPorcentaje(p.TasaNominalAnualMillonesimas)}.";
        AvisarExito(aviso);
    }

    private static bool TryParsearPerfiles(string texto, out List<PerfilSujetoCreditoDatos> lista)
    {
        lista = [];
        if (string.IsNullOrWhiteSpace(texto))
        {
            return true;
        }

        foreach (var linea in texto.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var partes = linea.Split('|', StringSplitOptions.TrimEntries);
            if (partes.Length != 5
                || !FormatosOperativos.TryParseEntero(partes[0], 18, 120, out var edadMin)
                || !FormatosOperativos.TryParseEntero(partes[1], edadMin, 120, out var edadMax)
                || !FormatosOperativos.TryParseCentavos(partes[4], out var ing, permitirCero: true))
            {
                return false;
            }

            lista.Add(new PerfilSujetoCreditoDatos
            {
                EdadMin = edadMin,
                EdadMax = edadMax,
                Actividades = partes[2],
                Genero = partes[3],
                IngresoMinimoCentavos = ing,
            });
        }

        return true;
    }

    private static bool TryParsearRequisitos(string texto, out List<RequisitoDocumentalProductoDatos> lista)
    {
        lista = [];
        if (string.IsNullOrWhiteSpace(texto))
        {
            return true;
        }

        foreach (var linea in texto.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var partes = linea.Split('|', StringSplitOptions.TrimEntries);
            if (partes.Length < 1 || string.IsNullOrWhiteSpace(partes[0]))
            {
                return false;
            }

            lista.Add(new RequisitoDocumentalProductoDatos
            {
                Documento = partes[0],
                Obligatorio = partes.Length < 2 || !partes[1].Equals("NO", StringComparison.OrdinalIgnoreCase),
                AplicaGarante = partes.Length >= 3 && partes[2].Equals("SI", StringComparison.OrdinalIgnoreCase),
            });
        }

        return true;
    }

    partial void OnSoloActivosChanged(bool value) => InvalidarProductos();

    private bool ContextoProductoVigente(Guid producto, Guid resolucion, int sesion, bool permiteAccion) =>
        EsSesionVigente(sesion) && PuedeEscribir && permiteAccion
        && Guid.TryParse(ProductoFilaSeleccionado?.Id, out var fila) && fila == producto
        && Guid.TryParse(ProductoGestionId, out var actual) && actual == producto
        && Guid.TryParse(GestionResolucionId, out var aprobacion) && aprobacion == resolucion;

    private void InvalidarProductos()
    {
        CancelarConsultaActiva(ConsultarProductosCommand);
        LimpiarProductos();
    }

    protected override void AlCambiarUsuario()
    {
        Referencias.Limpiar();
        base.AlCambiarUsuario();
        CancelarConsultaActiva(ConsultarProductosCommand);
    }

    protected override void AlLiberar()
    {
        Referencias.Limpiar();
        CancelarConsultaActiva(ConsultarProductosCommand);
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        Codigo = Nombre = SegmentoId = NuevoSegmentoCodigo = NuevoSegmentoNombre = NuevoSegmentoTasaMaxTexto =
            NuevoSegmentoNormaId = NuevoSegmentoDesde = TasaNominalTexto = MontoMinimoTexto = MontoMaximoTexto =
            VigenteDesde = ResolucionId = PerfilesTexto = RequisitosDocTexto = RiesgosIdentificados =
            ControlesRiesgo = FechaEvaluacionRiesgo = ProductoGestionId = GestionResolucionId = FechaRetiro =
            ResumenProducto = string.Empty;
        PlazoMaxMesesTexto = "12";
        PctEncajeTexto = GarantesRequeridosTexto = "0";
        Metodo = "FRANCES";
        NivelRiesgo = "BAJO";
        SoloActivos = UsarNuevoSegmento = ActivarAlDefinir = false;
        TextoBusqueda = string.Empty;
        ProductoGestionSeleccionado = null;
        GestionResolucionSeleccionada = null;
        ResolucionDefinicionSeleccionada = null;
        NuevoSegmentoNormaSeleccionada = null;
        SegmentoSeleccionado = null;
        LimpiarProductos();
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

        var productosTask = ConsultasRapidasCanal.ListarProductosCreditoActivosAsync(Canal, Plazo(), ct);
        var organosTask = ConsultasRapidasCanal.ListarSesionesYResolucionesAsync(Canal, Plazo(), ct);
        var normasTask = ConsultasRapidasCanal.ListarNormasAsync(Canal, Plazo(), ct);
        var consultaTask = ConsultarProductosCommand.CanExecute(null) ? ConsultarProductosCommand.ExecuteAsync(null) : Task.CompletedTask;
        await Task.WhenAll(productosTask, organosTask, normasTask, consultaTask);

        var (productos, avisoProductos) = await productosTask;
        ProductosDisponibles.Clear();
        foreach (var producto in productos)
        {
            ProductosDisponibles.Add(producto);
        }

        ProductoGestionSeleccionado = !string.IsNullOrWhiteSpace(ProductoGestionId)
            ? ProductosDisponibles.FirstOrDefault(x => string.Equals(x.ProductoId, ProductoGestionId, StringComparison.OrdinalIgnoreCase))
            : ProductosDisponibles.FirstOrDefault();

        var (_, resoluciones, avisoOrganos) = await organosTask;
        ResolucionesDisponibles.Clear();
        foreach (var resolucion in resoluciones)
        {
            ResolucionesDisponibles.Add(resolucion);
        }

        GestionResolucionSeleccionada = !string.IsNullOrWhiteSpace(GestionResolucionId)
            ? ResolucionesDisponibles.FirstOrDefault(x => string.Equals(x.ResolucionId, GestionResolucionId, StringComparison.OrdinalIgnoreCase))
            : ResolucionesDisponibles.FirstOrDefault();

        ResolucionDefinicionSeleccionada = !string.IsNullOrWhiteSpace(ResolucionId)
            ? ResolucionesDisponibles.FirstOrDefault(x => string.Equals(x.ResolucionId, ResolucionId, StringComparison.OrdinalIgnoreCase))
            : ResolucionesDisponibles.FirstOrDefault();

        var (normas, avisoNormas) = await normasTask;
        NormasDisponibles.Clear();
        foreach (var norma in normas)
        {
            NormasDisponibles.Add(norma);
        }

        NuevoSegmentoNormaSeleccionada = !string.IsNullOrWhiteSpace(NuevoSegmentoNormaId)
            ? NormasDisponibles.FirstOrDefault(x => string.Equals(x.NormaId, NuevoSegmentoNormaId, StringComparison.OrdinalIgnoreCase))
            : NormasDisponibles.FirstOrDefault();

        var aviso = avisoProductos ?? avisoOrganos ?? avisoNormas;
        if (!string.IsNullOrWhiteSpace(aviso))
        {
            PublicarAviso(TipoNotificacion.Advertencia, aviso);
        }
    }
}
