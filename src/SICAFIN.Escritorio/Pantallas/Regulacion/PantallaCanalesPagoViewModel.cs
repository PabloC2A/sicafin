using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Regulacion;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Modal para crear o editar la configuración de un canal de pago.</summary>
public sealed record FormularioConfigurarCanalPago(PantallaCanalesPagoViewModel Pantalla);

/// <summary>Panel lateral para validar descuentos por rol de pagos.</summary>
public sealed record FormularioValidarDescuentoRol(PantallaCanalesPagoViewModel Pantalla);

/// <summary>Fila tipada de canal de pago con datos para precargar edición.</summary>
public sealed record FilaCanalPago(
    string CanalId,
    string Codigo,
    string OrdenImputacionVisible,
    string ProductoId,
    string OrdenImputacionEdicion);

/// <summary>Configuración de canales de pago, orden de imputación y validación de descuento en rol.</summary>
public sealed partial class PantallaCanalesPagoViewModel : PantallaOperativaViewModel, IPantalla
{
    public PantallaCanalesPagoViewModel(CanalServicio canal) : base(canal)
    {
        BuscadorSocio = new BuscadorSocioPredictivoViewModel(canal, SeleccionarSocioAsync, BuscarTextoSocioAsync);
    }

    /// <inheritdoc />
    public string Titulo => "Canales de pago";

    /// <inheritdoc />
    public string Modulo => "Productos";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.ConfigurarCanalesDePago];

    private int _versionBusqueda;
    private CancellationTokenSource? _busqueda;
    private List<FilaCanalPago> _canalesConsultados = [];
    private bool _suprimirAvisoConsulta;

    private ServicioNormasYParametros.ServicioNormasYParametrosClient Cliente =>
        Canal.Cliente<ServicioNormasYParametros.ServicioNormasYParametrosClient>();

    public BuscadorSocioPredictivoViewModel BuscadorSocio { get; }
    public TablaTextoViewModel TablaCanales { get; } = new("CÓDIGO", "IMPUTACIÓN");
    public PaginadorLista<FilaCanalPago> PaginadorCanales { get; } = new(8);
    public ObservableCollection<OpcionFiltroProductoCanal> ProductosFiltroDisponibles { get; } =
        [new OpcionFiltroProductoCanal(string.Empty, "Todos los productos")];
    public ObservableCollection<OpcionProductoCreditoCatalogo> ProductosDisponibles { get; } = [];
    public ObservableCollection<OpcionResolucionOrganoCatalogo> ResolucionesDisponibles { get; } = [];

    // Consulta
    [ObservableProperty] public partial string FiltroProductoId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionFiltroProductoCanal? FiltroProductoSeleccionado { get; set; }
    [ObservableProperty] public partial string TextoBusqueda { get; set; } = string.Empty;

    // Configurar canal
    [ObservableProperty] public partial string CodigoCanal { get; set; } = string.Empty;
    [ObservableProperty] public partial string ProductoId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionProductoCreditoCatalogo? ProductoSeleccionado { get; set; }
    [ObservableProperty] public partial string OrdenImputacionTexto { get; set; } = "MORA, INTERES, CAPITAL";
    [ObservableProperty] public partial string ResolucionId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionResolucionOrganoCatalogo? ResolucionSeleccionada { get; set; }
    [ObservableProperty] public partial string ResumenCanal { get; private set; } = string.Empty;

    // Validación rol de pagos
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenSocio))]
    public partial string SocioId { get; set; } = string.Empty;

    [ObservableProperty] public partial string IdentificacionSocioBusqueda { get; set; } = string.Empty;
    [ObservableProperty] public partial string NombreSocioEncontrado { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenAutorizacionArchivo))]
    public partial string AutorizacionArchivoId { get; set; } = string.Empty;

    [ObservableProperty] public partial string RemuneracionTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string DescuentoSolicitadoTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenValidacionRol { get; private set; } = string.Empty;

    public string ResumenSocio => string.IsNullOrWhiteSpace(SocioId)
        ? "Sin socio vinculado. Busque en el padrón predictivo."
        : string.IsNullOrWhiteSpace(NombreSocioEncontrado)
            ? "Socio vinculado."
            : NombreSocioEncontrado;

    public string ResumenAutorizacionArchivo => string.IsNullOrWhiteSpace(AutorizacionArchivoId)
        ? "Sin archivo de autorización escrita vinculado."
        : "Archivo de autorización vinculado.";

    partial void OnTextoBusquedaChanged(string value) => AplicarFiltroCanales();

    private void AplicarFiltroCanales()
    {
        var texto = TextoBusqueda.Trim();
        var filtrados = texto.Length == 0
            ? _canalesConsultados
            : _canalesConsultados.Where(c =>
                c.Codigo.Contains(texto, StringComparison.OrdinalIgnoreCase)
                || c.OrdenImputacionVisible.Contains(texto, StringComparison.OrdinalIgnoreCase)).ToList();
        PaginadorCanales.RefrescarFuente(filtrados);
    }

    partial void OnFiltroProductoSeleccionadoChanged(OpcionFiltroProductoCanal? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.ProductoId) || string.IsNullOrWhiteSpace(FiltroProductoId)))
        {
            FiltroProductoId = value.ProductoId;
        }
    }

    partial void OnProductoSeleccionadoChanged(OpcionProductoCreditoCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.ProductoId) || string.IsNullOrWhiteSpace(ProductoId)))
        {
            ProductoId = value.ProductoId;
        }
    }

    partial void OnResolucionSeleccionadaChanged(OpcionResolucionOrganoCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.ResolucionId) || string.IsNullOrWhiteSpace(ResolucionId)))
        {
            ResolucionId = value.ResolucionId;
        }
    }

    partial void OnNombreSocioEncontradoChanged(string value) => OnPropertyChanged(nameof(ResumenSocio));

    partial void OnIdentificacionSocioBusquedaChanged(string value)
    {
        _versionBusqueda++;
        _busqueda?.Cancel();
        SocioId = NombreSocioEncontrado = ResumenValidacionRol = string.Empty;
    }

    private Task SeleccionarSocioAsync(OpcionBusquedaSocio opcion)
    {
        if (string.IsNullOrWhiteSpace(opcion.SocioId))
        {
            PublicarAviso(TipoNotificacion.Advertencia, "La persona seleccionada no es un socio activo.");
            return Task.CompletedTask;
        }

        SocioId = opcion.SocioId;
        NombreSocioEncontrado = opcion.NombreCompleto;
        BuscadorSocio.Texto = opcion.NombreCompleto;
        AvisarExito($"Socio seleccionado: {opcion.NombreCompleto}.");
        return Task.CompletedTask;
    }

    private Task BuscarTextoSocioAsync(string texto)
    {
        IdentificacionSocioBusqueda = texto;
        return string.IsNullOrWhiteSpace(texto) ? Task.CompletedTask : BuscarSocioCommand.ExecuteAsync(null);
    }

    [RelayCommand]
    private void AbrirNuevoCanal()
    {
        if (!PuedeEscribir)
        {
            return;
        }

        CodigoCanal = string.Empty;
        OrdenImputacionTexto = "MORA, INTERES, CAPITAL";
        ProductoSeleccionado = ProductosDisponibles.FirstOrDefault(x => string.Equals(x.ProductoId, ProductoId, StringComparison.OrdinalIgnoreCase))
            ?? ProductosDisponibles.FirstOrDefault();
        ResolucionSeleccionada = ResolucionesDisponibles.FirstOrDefault(x => string.Equals(x.ResolucionId, ResolucionId, StringComparison.OrdinalIgnoreCase))
            ?? ResolucionesDisponibles.FirstOrDefault();
        AbrirModalFlotante(new FormularioConfigurarCanalPago(this), 640);
    }

    [RelayCommand]
    private void EditarCanal(FilaCanalPago? fila)
    {
        if (!PuedeEscribir || fila is null)
        {
            return;
        }

        CodigoCanal = fila.Codigo;
        OrdenImputacionTexto = fila.OrdenImputacionEdicion;
        if (!string.IsNullOrWhiteSpace(fila.ProductoId))
        {
            ProductoId = fila.ProductoId;
            ProductoSeleccionado = ProductosDisponibles.FirstOrDefault(x => string.Equals(x.ProductoId, fila.ProductoId, StringComparison.OrdinalIgnoreCase))
                ?? ProductosDisponibles.FirstOrDefault();
        }
        ResolucionSeleccionada = ResolucionesDisponibles.FirstOrDefault(x => string.Equals(x.ResolucionId, ResolucionId, StringComparison.OrdinalIgnoreCase))
            ?? ResolucionesDisponibles.FirstOrDefault();
        AbrirModalFlotante(new FormularioConfigurarCanalPago(this), 640);
    }

    [RelayCommand]
    private void AbrirValidarRol()
    {
        if (!PuedeEscribir)
        {
            return;
        }

        AbrirDrawerFlotante(new FormularioValidarDescuentoRol(this));
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task BuscarSocioAsync(CancellationToken ct)
    {
        var version = ++_versionBusqueda;
        _busqueda?.Cancel();
        SocioId = NombreSocioEncontrado = ResumenValidacionRol = string.Empty;
        var documento = IdentificacionSocioBusqueda.Trim();
        if (documento.Length < 5)
        {
            AvisarError("Ingrese un número de cédula o RUC válido para buscar al socio.");
            return;
        }

        using var busqueda = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _busqueda = busqueda;
        var tipoDocumento = documento.Length == 13 ? "R" : "C";
        (SocioRapidoEncontrado? socio, string? aviso) resultado;
        try
        {
            resultado = await ConsultasRapidasCanal.BuscarPersonaPorIdentificacionAsync(
                Canal, tipoDocumento, documento, Plazo(), busqueda.Token);
        }
        catch (OperationCanceledException) when (busqueda.IsCancellationRequested)
        {
            return;
        }
        finally
        {
            if (ReferenceEquals(_busqueda, busqueda))
            {
                _busqueda = null;
            }
        }
        if (version != _versionBusqueda || busqueda.IsCancellationRequested)
        {
            return;
        }
        var (socio, aviso) = resultado;
        if (socio is null || !socio.EsSocio || string.IsNullOrWhiteSpace(socio.SocioId))
        {
            PublicarAviso(TipoNotificacion.Advertencia, aviso ?? "No se encontró un socio activo con esa identificación.");
            return;
        }

        SocioId = socio.SocioId;
        NombreSocioEncontrado = socio.NombreCompleto;
        AvisarExito($"Socio seleccionado: {socio.NombreCompleto}.");
    }

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        var op = Canal.Operativo;
        FiltroProductoId = ProductoId = op.UltimoProductoCreditoId ?? string.Empty;
        ResolucionId = op.UltimaResolucionOrganoId ?? string.Empty;
        SocioId = op.UltimoSocioId ?? string.Empty;
        if (!string.IsNullOrEmpty(SocioId))
        {
            NombreSocioEncontrado = "Socio precargado desde la sesión";
        }
    }

    private async Task ConsultarCanalesSilenciosoAsync(CancellationToken ct)
    {
        _suprimirAvisoConsulta = true;
        try
        {
            await ConsultarCanalesAsync(ct);
        }
        finally
        {
            _suprimirAvisoConsulta = false;
        }
    }

    [RelayCommand]
    private Task ConsultarCanalesAsync(CancellationToken ct)
    {
        if (!FormatosOperativos.TryParseUuidOpcional(FiltroProductoId, out var producto))
        {
            AvisarError("El identificador de producto del filtro no es válido.");
            return Task.CompletedTask;
        }

        var anunciar = !_suprimirAvisoConsulta;
        return LeerAsync(
            token => Cliente.ConsultarCanalesPagoAsync(
                new ConsultarCanalesPagoSolicitud { ProductoId = producto },
                deadline: Plazo(),
                cancellationToken: token),
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                _canalesConsultados = r.Canales.Select(c =>
                {
                    var ordenados = c.OrdenImputacion.OrderBy(o => o.Orden).ToArray();
                    return new FilaCanalPago(
                        c.CanalId,
                        c.Codigo,
                        string.Join(" → ", ordenados.Select(o => $"{o.Orden}. {EtiquetasRegulacion.Visible(o.Componente)}")),
                        ordenados.FirstOrDefault()?.ProductoId ?? string.Empty,
                        ordenados.Length == 0 ? "MORA, INTERES, CAPITAL" : string.Join(", ", ordenados.Select(o => o.Componente)));
                }).ToList();
                AplicarFiltroCanales();
                TablaCanales.Cargar(_canalesConsultados.Select(c => new FilaTexto(c.Codigo, c.OrdenImputacionVisible, Id: c.CanalId)));
                if (anunciar)
                {
                    AvisarExito($"Se encontraron {r.Canales.Count} canal(es) de pago.");
                }
            },
            "No se pudieron consultar los canales de pago.",
            ct,
            LimpiarCanales);
    }

    private void LimpiarCanales()
    {
        _canalesConsultados.Clear();
        PaginadorCanales.RefrescarFuente([]);
        TablaCanales.Limpiar();
    }

    [RelayCommand]
    private async Task ConfigurarCanalAsync(CancellationToken ct)
    {
        if (!PuedeEscribir)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(CodigoCanal)
            || !FormatosOperativos.TryParseUuid(ProductoId, out var producto)
            || !FormatosOperativos.TryParseUuid(ResolucionId, out var resolucion))
        {
            AvisarError("Verifique código del canal, producto de crédito y resolución aprobatoria.");
            return;
        }

        var componentes = OrdenImputacionTexto.Split([',', ';', '>', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (componentes.Length == 0)
        {
            AvisarError("Indique al menos un componente de imputación (MORA, INTERES, CAPITAL).");
            return;
        }

        var prodStr = producto.ToString("D");
        var solicitud = new ConfigurarCanalPagoSolicitud
        {
            CodigoCanal = CodigoCanal.Trim(),
            ProductoId = prodStr,
            ResolucionId = resolucion.ToString("D"),
        };
        for (var i = 0; i < componentes.Length; i++)
        {
            solicitud.OrdenImputacion.Add(new PosicionImputacionDatos
            {
                ProductoId = prodStr,
                Componente = componentes[i].ToUpperInvariant(),
                Orden = i + 1,
            });
        }

        var guardado = false;
        await EscribirAsync(
            "D12.ConfigurarCanalPago",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.ConfigurarCanalPagoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito && r.Canal is not null ? null : ErrorPorDefecto(r.Error, "No se pudo configurar el canal de pago."),
            r =>
            {
                guardado = true;
                ResumenCanal = $"Canal {r.Canal.Codigo} configurado con {r.Canal.OrdenImputacion.Count} posición(es).";
                CerrarFormularioFlotanteAlExito();
                AvisarExito("Canal de pago configurado.");
            },
            ct);
        if (guardado && !ct.IsCancellationRequested)
        {
            await ConsultarCanalesSilenciosoAsync(ct);
        }
    }

    [RelayCommand]
    private async Task ValidarRolPagosAsync(CancellationToken ct)
    {
        if (!PuedeEscribir)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(SocioId, out var socio)
            || !FormatosOperativos.TryParseUuid(AutorizacionArchivoId, out var archivo)
            || !FormatosOperativos.TryParseCentavos(RemuneracionTexto, out var remuneracion)
            || !FormatosOperativos.TryParseCentavos(DescuentoSolicitadoTexto, out var descuento))
        {
            AvisarError("Verifique socio, archivo de autorización escrita, remuneración y descuento solicitado.");
            return;
        }

        var solicitud = new ValidarDescuentoRolPagosSolicitud
        {
            SocioId = socio.ToString("D"),
            AutorizacionEscritaArchivoId = archivo.ToString("D"),
            RemuneracionInformadaCentavos = remuneracion,
            DescuentoSolicitadoCentavos = descuento,
        };

        await EscribirAsync(
            "D12.ValidarDescuentoRolPagos",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.ValidarDescuentoRolPagosAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito && r.Validacion is not null ? null : ErrorPorDefecto(r.Error, "No se pudo validar el descuento en rol de pagos."),
            r =>
            {
                var v = r.Validacion;
                ResumenValidacionRol = $"Validado el {FechaVisible.Formatear(v.FechaEvaluacion)} · Tope permitido {FormatosOperativos.FormatearDolares(v.DescuentoMaximoPermitidoCentavos)} ({FormatosOperativos.FormatearPorcentaje(v.PorcentajeMaximoMillonesimas)}).";
                CerrarFormularioFlotanteAlExito();
                AvisarExito("Descuento por rol de pagos validado.");
            },
            ct);
    }

    partial void OnFiltroProductoIdChanged(string value) => InvalidarCanales();

    private void InvalidarCanales()
    {
        CancelarConsultaActiva(ConsultarCanalesCommand);
        LimpiarCanales();
    }

    protected override void AlCambiarUsuario()
    {
        _versionBusqueda++;
        _busqueda?.Cancel();
        BuscadorSocio.Texto = string.Empty;
        base.AlCambiarUsuario();
        CancelarConsultaActiva(ConsultarCanalesCommand);
    }

    protected override void AlLiberar()
    {
        _versionBusqueda++;
        _busqueda?.Cancel();
        CancelarConsultaActiva(ConsultarCanalesCommand);
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        FiltroProductoId = TextoBusqueda = CodigoCanal = ProductoId = ResolucionId = ResumenCanal =
            SocioId = IdentificacionSocioBusqueda = NombreSocioEncontrado =
            AutorizacionArchivoId = RemuneracionTexto = DescuentoSolicitadoTexto = ResumenValidacionRol = string.Empty;
        BuscadorSocio.Texto = string.Empty;
        OrdenImputacionTexto = "MORA, INTERES, CAPITAL";
        FiltroProductoSeleccionado = ProductosFiltroDisponibles.FirstOrDefault();
        ProductoSeleccionado = null;
        ResolucionSeleccionada = null;
        LimpiarCanales();
    }

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        if (UsuarioActualId is null)
        {
            return;
        }

        var version = VersionSesion;
        var productosTask = ConsultasRapidasCanal.ListarProductosCreditoActivosAsync(Canal, Plazo(), ct);
        var organosTask = ConsultasRapidasCanal.ListarSesionesYResolucionesAsync(Canal, Plazo(), ct);
        await Task.WhenAll(productosTask, organosTask);
        if (ct.IsCancellationRequested || !EsSesionVigente(version))
        {
            return;
        }

        var (productos, avisoProductos) = await productosTask;
        ProductosDisponibles.Clear();
        ProductosFiltroDisponibles.Clear();
        ProductosFiltroDisponibles.Add(new OpcionFiltroProductoCanal(string.Empty, "Todos los productos"));
        foreach (var producto in productos)
        {
            ProductosDisponibles.Add(producto);
            ProductosFiltroDisponibles.Add(new OpcionFiltroProductoCanal(producto.ProductoId, producto.Etiqueta));
        }

        FiltroProductoSeleccionado = string.IsNullOrWhiteSpace(FiltroProductoId)
            ? ProductosFiltroDisponibles.FirstOrDefault()
            : ProductosFiltroDisponibles.FirstOrDefault(x => string.Equals(x.ProductoId, FiltroProductoId, StringComparison.OrdinalIgnoreCase));

        ProductoSeleccionado = !string.IsNullOrWhiteSpace(ProductoId)
            ? ProductosDisponibles.FirstOrDefault(x => string.Equals(x.ProductoId, ProductoId, StringComparison.OrdinalIgnoreCase))
            : ProductosDisponibles.FirstOrDefault();

        var (_, resoluciones, avisoOrganos) = await organosTask;
        ResolucionesDisponibles.Clear();
        foreach (var resolucion in resoluciones)
        {
            ResolucionesDisponibles.Add(resolucion);
        }

        ResolucionSeleccionada = !string.IsNullOrWhiteSpace(ResolucionId)
            ? ResolucionesDisponibles.FirstOrDefault(x => string.Equals(x.ResolucionId, ResolucionId, StringComparison.OrdinalIgnoreCase))
            : ResolucionesDisponibles.FirstOrDefault();

        if (ConsultarCanalesCommand.CanExecute(null))
        {
            await ConsultarCanalesSilenciosoAsync(ct);
        }

        var aviso = avisoProductos ?? avisoOrganos;
        if (!string.IsNullOrWhiteSpace(aviso))
        {
            PublicarAviso(TipoNotificacion.Advertencia, aviso);
        }
    }

    public sealed record OpcionFiltroProductoCanal(string ProductoId, string Etiqueta) : IOpcionEtiqueta;
}
