using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Regulacion;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Contratos.Comun;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Formulario lateral para definir un producto de crédito.</summary>
public sealed record FormularioDefinirProductoCredito(PantallaProductosCreditoViewModel Pantalla);

/// <summary>Definición y ciclo de vida de productos de crédito y segmentos.</summary>
public sealed partial class PantallaProductosCreditoViewModel : PantallaOperativaViewModel, IPantalla
{
    private readonly Dictionary<string, string> _segmentosPorProducto = new(StringComparer.Ordinal);

    public PantallaProductosCreditoViewModel(CanalServicio canal) : base(canal)
    {
        TablaProductos.FilaSeleccionada += fila =>
        {
            if (fila.Id is { Length: > 0 } id)
            {
                ProductoGestionId = id;
                Canal.Operativo.UltimoProductoCreditoId = id;
                if (_segmentosPorProducto.TryGetValue(id, out var seg))
                {
                    SegmentoId = seg;
                    Canal.Operativo.UltimoSegmentoCreditoId = seg;
                }
            }
        };
    }

    /// <inheritdoc />
    public string Titulo => "Productos de crédito";

    /// <inheritdoc />
    public string Modulo => "Productos";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.DefinirProductoDeCredito];


    private ServicioNormasYParametros.ServicioNormasYParametrosClient Cliente =>
        Canal.Cliente<ServicioNormasYParametros.ServicioNormasYParametrosClient>();

    public IReadOnlyList<string> MetodosAmortizacion { get; } = ["FRANCES", "ALEMAN"];
    public IReadOnlyList<string> NivelesRiesgo { get; } = ["BAJO", "MEDIO", "ALTO"];

    public TablaTextoViewModel TablaProductos { get; } = new("CÓDIGO", "NOMBRE", "MÉTODO / TASA", "MONTOS", "ESTADO");
    public ObservableCollection<OpcionProductoCreditoCatalogo> ProductosDisponibles { get; } = [];
    public ObservableCollection<OpcionResolucionOrganoCatalogo> ResolucionesDisponibles { get; } = [];
    public ObservableCollection<OpcionNormaCatalogo> NormasDisponibles { get; } = [];

    [ObservableProperty] public partial OpcionProductoCreditoCatalogo? ProductoGestionSeleccionado { get; set; }
    [ObservableProperty] public partial OpcionResolucionOrganoCatalogo? GestionResolucionSeleccionada { get; set; }
    [ObservableProperty] public partial OpcionResolucionOrganoCatalogo? ResolucionDefinicionSeleccionada { get; set; }
    [ObservableProperty] public partial OpcionNormaCatalogo? NuevoSegmentoNormaSeleccionada { get; set; }

    // Consulta
    [ObservableProperty] public partial bool SoloActivos { get; set; }

    // Definición
    [ObservableProperty] public partial string Codigo { get; set; } = string.Empty;
    [ObservableProperty] public partial string Nombre { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenSegmento))]
    public partial string SegmentoId { get; set; } = string.Empty;

    public string ResumenSegmento => string.IsNullOrWhiteSpace(SegmentoId)
        ? "Sin segmento existente vinculado. Selecciona un producto de la tabla o marca Crear segmento nuevo abajo."
        : $"Segmento existente vinculado ({SegmentoId.Trim()}).";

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
                _segmentosPorProducto.Clear();
                foreach (var p in r.Productos)
                {
                    if (!string.IsNullOrWhiteSpace(p.SegmentoId))
                    {
                        _segmentosPorProducto[p.ProductoId] = p.SegmentoId;
                    }
                }

                TablaProductos.Cargar(r.Productos.Select(p => new FilaTexto(
                    p.Codigo,
                    p.Nombre,
                    $"{p.Metodo} · {FormatosOperativos.FormatearPorcentaje(p.TasaNominalAnualMillonesimas)}",
                    $"{FormatosOperativos.FormatearDolares(p.MontoMinimoCentavos)} - {FormatosOperativos.FormatearDolares(p.MontoMaximoCentavos)}",
                    p.Estado,
                    p.ProductoId)));
                if (r.Productos.FirstOrDefault() is { } primero && string.IsNullOrWhiteSpace(ProductoGestionId))
                {
                    ProductoGestionId = primero.ProductoId;
                    Canal.Operativo.UltimoProductoCreditoId = primero.ProductoId;
                    Canal.Operativo.UltimoSegmentoCreditoId = primero.SegmentoId;
                }

                AvisarExito($"Se encontraron {r.Productos.Count} producto(s) de crédito.");
            },
            "No se pudieron consultar los productos de crédito.",
            ct,
            TablaProductos.Limpiar);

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
        if (!PuedeEditar)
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
        if (!PuedeEditar)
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
            r => GuardarProducto(r.Producto, "Producto de crédito activado."),
            ct);
    }

    [RelayCommand]
    private void SolicitarSuspension()
    {
        if (!PuedeEditar)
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

        Confirmar(
            "Suspender producto de crédito",
            $"Se suspenderá el producto {solicitud.ProductoId}.",
            "Suspender",
            ct => EscribirAsync(
                "D12.SuspenderProductoCredito",
                (id, token) =>
                {
                    solicitud.ComandoId = id;
                    return Cliente.SuspenderProductoCreditoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                },
                static r => r.Exito && r.Producto is not null ? null : ErrorPorDefecto(r.Error, "No se pudo suspender el producto."),
                r => GuardarProducto(r.Producto, "Producto suspendido."),
                ct));
    }

    [RelayCommand]
    private void SolicitarRetiro()
    {
        if (!PuedeEditar)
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

        Confirmar(
            "Retirar producto de crédito",
            $"Se retirará definitivamente el producto {solicitud.ProductoId}.",
            "Retirar producto",
            ct => EscribirAsync(
                "D12.RetirarProductoCredito",
                (id, token) =>
                {
                    solicitud.ComandoId = id;
                    return Cliente.RetirarProductoCreditoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                },
                static r => r.Exito && r.Producto is not null ? null : ErrorPorDefecto(r.Error, "No se pudo retirar el producto."),
                r => GuardarProducto(r.Producto, "Producto retirado."),
                ct));
    }

    private void GuardarProducto(ProductoCreditoDatos p, string aviso)
    {
        Canal.Operativo.UltimoProductoCreditoId = p.ProductoId;
        Canal.Operativo.UltimoSegmentoCreditoId = p.SegmentoId;
        ProductoGestionId = p.ProductoId;
        SegmentoId = p.SegmentoId;
        ResumenProducto = $"Producto {p.Codigo} ({p.ProductoId}) · Estado {p.Estado} · Segmento {p.CodigoSegmento} · Tasa {FormatosOperativos.FormatearPorcentaje(p.TasaNominalAnualMillonesimas)}.";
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

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        CancelarConsultaActiva(ConsultarProductosCommand);
    }

    protected override void AlLiberar()
    {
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
        ProductoGestionSeleccionado = null;
        GestionResolucionSeleccionada = null;
        ResolucionDefinicionSeleccionada = null;
        NuevoSegmentoNormaSeleccionada = null;
        TablaProductos.Limpiar();
    }

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        if (UsuarioActualId is null)
        {
            return;
        }

        var productosTask = ConsultasRapidasCanal.ListarProductosCreditoActivosAsync(Canal, Plazo(), ct);
        var organosTask = ConsultasRapidasCanal.ListarSesionesYResolucionesAsync(Canal, Plazo(), ct);
        var normasTask = ConsultasRapidasCanal.ListarNormasAsync(Canal, Plazo(), ct);
        var consultaTask = ConsultarProductosCommand.CanExecute(null) ? ConsultarProductosCommand.ExecuteAsync(null) : Task.CompletedTask;
        await Task.WhenAll(productosTask, organosTask, normasTask, consultaTask);

        var (productos, avisoProductos) = await productosTask.ConfigureAwait(false);
        ProductosDisponibles.Clear();
        foreach (var producto in productos)
        {
            ProductosDisponibles.Add(producto);
        }

        ProductoGestionSeleccionado = !string.IsNullOrWhiteSpace(ProductoGestionId)
            ? ProductosDisponibles.FirstOrDefault(x => string.Equals(x.ProductoId, ProductoGestionId, StringComparison.OrdinalIgnoreCase))
            : ProductosDisponibles.FirstOrDefault();

        var (_, resoluciones, avisoOrganos) = await organosTask.ConfigureAwait(false);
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

        var (normas, avisoNormas) = await normasTask.ConfigureAwait(false);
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
