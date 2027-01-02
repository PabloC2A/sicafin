using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Regulacion;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Consulta y mantiene productos de ahorro.</summary>
public sealed partial class PantallaNormativaViewModel(CanalServicio canal) : PantallaEscrituraViewModel(canal), IPantalla
{
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-EC");

    /// <inheritdoc />
    public string Titulo => "Productos de ahorro";

    /// <inheritdoc />
    public string Modulo => "Normas y parámetros";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.DefinirProductoDeAhorro];


    [ObservableProperty]
    public partial bool SoloActivos { get; set; }

    [ObservableProperty]
    public partial string TextoBusqueda { get; set; } = string.Empty;

    [ObservableProperty]
    public partial IReadOnlyList<FilaProductoAhorro> Productos { get; private set; } = [];

    /// <summary>Paginación local de los productos consultados.</summary>
    public PaginadorLista<FilaProductoAhorro> PaginadorProductos { get; } = new();

    /// <summary>Resoluciones institucionales disponibles para aprobar productos y cambios.</summary>
    public ObservableCollection<OpcionResolucionOrganoCatalogo> ResolucionesDisponibles { get; } = [];

    /// <summary>Resoluciones disponibles para el campo opcional de evaluación de riesgos.</summary>
    public ObservableCollection<OpcionResolucionOrganoCatalogo> ResolucionesEvaluacionDisponibles { get; } =
    [
        new(string.Empty, "Usar la misma resolución de activación"),
    ];

    [ObservableProperty] public partial OpcionResolucionOrganoCatalogo? ResolucionProductoSeleccionada { get; set; }
    [ObservableProperty] public partial OpcionResolucionOrganoCatalogo? ResolucionCambioSeleccionada { get; set; }
    [ObservableProperty] public partial OpcionResolucionOrganoCatalogo? ResolucionEvaluacionSeleccionada { get; set; }

    partial void OnResolucionProductoSeleccionadaChanged(OpcionResolucionOrganoCatalogo? value)
    {
        if (value is { ResolucionId.Length: > 0 })
        {
            ResolucionProducto = value.ResolucionId;
        }
    }

    partial void OnResolucionCambioSeleccionadaChanged(OpcionResolucionOrganoCatalogo? value)
    {
        if (value is { ResolucionId.Length: > 0 })
        {
            ResolucionCambio = value.ResolucionId;
        }
    }

    partial void OnResolucionEvaluacionSeleccionadaChanged(OpcionResolucionOrganoCatalogo? value)
    {
        if (value is not null)
        {
            ResolucionEvaluacion = value.ResolucionId;
        }
    }

    partial void OnProductosChanged(IReadOnlyList<FilaProductoAhorro> value) =>
        AplicarFiltroLocal();

    partial void OnTextoBusquedaChanged(string value) =>
        AplicarFiltroLocal();

    private void AplicarFiltroLocal()
    {
        var texto = TextoBusqueda.Trim();
        var filtrados = texto.Length == 0
            ? Productos
            : Productos.Where(p =>
                p.Codigo.Contains(texto, StringComparison.OrdinalIgnoreCase)
                || p.Nombre.Contains(texto, StringComparison.OrdinalIgnoreCase)).ToArray();
        PaginadorProductos.RefrescarFuente(filtrados);
    }

    private bool _suprimirAvisoConsulta;

    private async Task ConsultarSilenciosoAsync(CancellationToken ct)
    {
        _suprimirAvisoConsulta = true;
        try
        {
            await ConsultarAsync(ct);
        }
        finally
        {
            _suprimirAvisoConsulta = false;
        }
    }

    [RelayCommand]
    private async Task ConsultarAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        var soloActivos = SoloActivos;
        var silencioso = _suprimirAvisoConsulta;
        if (!silencioso)
        {
            Productos = [];
            Mensaje = null;
        }
        Ocupado = true;
        try
        {
            using var llamada = Canal.Cliente<ServicioNormasYParametros.ServicioNormasYParametrosClient>()
                .ConsultarProductosAhorroAsync(new ConsultarProductosAhorroSolicitud { SoloActivos = soloActivos },
                    deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync;
            if (ct.IsCancellationRequested)
            {
                return;
            }

            if (respuesta.Error is { } error)
            {
                if (!silencioso)
                {
                    PublicarAviso(TipoNotificacion.Error, string.IsNullOrWhiteSpace(error.Mensaje) ? "No se pudo consultar los productos de ahorro." : error.Mensaje, error.Codigo);
                    NotificarErrorSesion(error.Codigo);
                }
                return;
            }

            Productos = respuesta.Productos.Select(Mapear).ToArray();
            if (!silencioso)
            {
                Mensaje = Productos.Count == 0
                    ? (soloActivos ? "No encontramos productos de ahorro activos." : "No encontramos productos de ahorro.")
                    : null;
            }
        }
        catch (RpcException error)
        {
            if (!ct.IsCancellationRequested && !silencioso)
            {
                PublicarAviso(TipoNotificacion.Error, "No se pudo consultar. Compruebe la conexión e intente nuevamente.");
                NotificarErrorSesion(error.Trailers.GetValue("codigo-error"));
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Al cerrar o cambiar de sesión se descarta la consulta anterior.
        }
        finally
        {
            Ocupado = false;
        }
    }

    protected override void AlCambiarUsuario()
    {
        CancelarOperaciones();
        SoloActivos = false;
        TextoBusqueda = string.Empty;
    }

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        var version = VersionSesion;
        var consultaTask = ConsultarCommand.CanExecute(null) ? ConsultarCommand.ExecuteAsync(null) : Task.CompletedTask;
        var resolucionesTask = ConsultasRapidasCanal.ListarSesionesYResolucionesAsync(
            Canal,
            Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)),
            ct);
        await Task.WhenAll(consultaTask, resolucionesTask);
        if (ct.IsCancellationRequested || !EsSesionVigente(version))
        {
            return;
        }

        var (_, resoluciones, _) = await resolucionesTask;
        ResolucionesDisponibles.Clear();
        ResolucionesEvaluacionDisponibles.Clear();
        ResolucionesEvaluacionDisponibles.Add(new OpcionResolucionOrganoCatalogo(string.Empty, "Usar la misma resolución de activación"));
        foreach (var r in resoluciones)
        {
            ResolucionesDisponibles.Add(r);
            ResolucionesEvaluacionDisponibles.Add(r);
        }

        if (ResolucionesDisponibles.Count > 0)
        {
            ResolucionProductoSeleccionada ??= ResolucionesDisponibles[0];
            ResolucionCambioSeleccionada ??= ResolucionesDisponibles[0];
        }

        ResolucionEvaluacionSeleccionada ??= ResolucionesEvaluacionDisponibles[0];
    }

    protected override void AlLiberar() => CancelarOperaciones();

    protected override void LimpiarFormulario()
    {
        LimpiarEditorProducto();
        LimpiarCambio();
        Productos = [];
    }

    private void CancelarOperaciones()
    {
        ConsultarCommand.Cancel();
        GuardarProductoCommand.Cancel();
        ConfirmarCambioCommand.Cancel();
        VerificarCommand.Cancel();
    }

    partial void OnSoloActivosChanged(bool value)
    {
        Productos = [];
        Mensaje = null;
    }

    private static FilaProductoAhorro Mapear(ProductoAhorroDatos producto)
    {
        var estado = producto.Estado switch
        {
            "EN_EVALUACION" => "En evaluación",
            "ACTIVO" => "Activo",
            "SUSPENDIDO" => "Suspendido",
            "RETIRADO" => "Retirado",
            _ => producto.Estado,
        };

        var condiciones = producto.Condiciones;
        var tasas = condiciones is { Tasas.Count: > 0 }
            ? string.Join(Environment.NewLine, condiciones.Tasas
                .OrderByDescending(tasa => tasa.VigenteDesde, StringComparer.Ordinal).Select(FormatearTasa))
            : "Sin tasas registradas";

        return new FilaProductoAhorro(
            producto.Codigo, producto.Nombre, estado, FormatosOperativos.FormatearDolares(producto.MontoMinimoAperturaCentavos),
            condiciones is null ? "No informado" : FormatosOperativos.FormatearDolares(condiciones.SaldoMinimoCentavos), tasas,
            Guid.TryParseExact(producto.ProductoId, "D", out var productoId) ? productoId : Guid.Empty, producto.Estado,
            Guid.TryParseExact(condiciones?.VersionProductoId, "D", out var versionProductoId) ? versionProductoId : Guid.Empty,
            Guid.TryParseExact(producto.EvaluacionRiesgoId, "D", out var evaluacionId) && evaluacionId != Guid.Empty);
    }

    private static string FormatearTasa(TasaAhorroDatos tasa)
    {
        var porcentaje = (tasa.TasaNominalAnualMillonesimas / 10_000m).ToString("0.####", Cultura);
        var vigencia = string.IsNullOrEmpty(tasa.VigenteHasta)
            ? $"desde {FechaVisible.Formatear(tasa.VigenteDesde)}"
            : $"{FechaVisible.Formatear(tasa.VigenteDesde)} a {FechaVisible.Formatear(tasa.VigenteHasta)}";
        return $"{porcentaje} % · {vigencia}";
    }
}

/// <summary>Datos de consulta formateados para la presentación en escritorio.</summary>
public sealed record FilaProductoAhorro(
    string Codigo, string Nombre, string Estado, string MinimoApertura, string SaldoMinimo, string Tasas,
    Guid ProductoId, string EstadoCodigo, Guid VersionProductoId, bool TieneEvaluacion)
{
    public bool PuedeActivar => ProductoId != Guid.Empty && EstadoCodigo is "EN_EVALUACION" or "SUSPENDIDO";
    public bool PuedeSuspender => ProductoId != Guid.Empty && EstadoCodigo == "ACTIVO";
    public bool PuedeRetirar => ProductoId != Guid.Empty && EstadoCodigo is "ACTIVO" or "SUSPENDIDO";
    public bool PuedeFijarTasa => ProductoId != Guid.Empty && VersionProductoId != Guid.Empty
        && EstadoCodigo is "ACTIVO" or "SUSPENDIDO" or "EN_EVALUACION";
    public bool SinAcciones => !(PuedeActivar || PuedeSuspender || PuedeRetirar || PuedeFijarTasa);
}
