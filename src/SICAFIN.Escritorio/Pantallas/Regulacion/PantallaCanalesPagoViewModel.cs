using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Regulacion;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Configuración de canales de pago, orden de imputación y validación de descuento en rol.</summary>
public sealed partial class PantallaCanalesPagoViewModel(CanalServicio canal)
    : PantallaOperativaViewModel(canal), IPantalla
{
    /// <inheritdoc />
    /// <inheritdoc />
    public string Titulo => "Canales de pago";

    /// <inheritdoc />
    public string Modulo => "Productos";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.ConfigurarCanalesDePago];


    private ServicioNormasYParametros.ServicioNormasYParametrosClient Cliente =>
        Canal.Cliente<ServicioNormasYParametros.ServicioNormasYParametrosClient>();

    public TablaTextoViewModel TablaCanales { get; } = new("CANAL", "CÓDIGO", "IMPUTACIÓN", string.Empty, string.Empty);
    public ObservableCollection<OpcionFiltroProductoCanal> ProductosFiltroDisponibles { get; } =
        [new OpcionFiltroProductoCanal(string.Empty, "Todos los productos")];
    public ObservableCollection<OpcionProductoCreditoCatalogo> ProductosDisponibles { get; } = [];
    public ObservableCollection<OpcionResolucionOrganoCatalogo> ResolucionesDisponibles { get; } = [];

    // Consulta
    [ObservableProperty] public partial string FiltroProductoId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionFiltroProductoCanal? FiltroProductoSeleccionado { get; set; }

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
        ? "Sin socio vinculado. Busca por cédula o RUC."
        : string.IsNullOrWhiteSpace(NombreSocioEncontrado)
            ? $"Socio vinculado ({SocioId.Trim()})."
            : $"{NombreSocioEncontrado} ({SocioId.Trim()}).";

    public string ResumenAutorizacionArchivo => string.IsNullOrWhiteSpace(AutorizacionArchivoId)
        ? "Sin archivo de autorización escrita vinculado."
        : $"Archivo de autorización vinculado ({AutorizacionArchivoId.Trim()}).";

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

    [RelayCommand]
    private async Task BuscarSocioAsync(CancellationToken ct)
    {
        var documento = IdentificacionSocioBusqueda.Trim();
        if (documento.Length < 5)
        {
            AvisarError("Ingrese un número de cédula o RUC válido para buscar al socio.");
            return;
        }

        var tipoDocumento = documento.Length == 13 ? "R" : "C";
        var (socio, aviso) = await ConsultasRapidasCanal.BuscarPersonaPorIdentificacionAsync(
            Canal,
            tipoDocumento,
            documento,
            Plazo(),
            ct);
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
    }

    [RelayCommand]
    private Task ConsultarCanalesAsync(CancellationToken ct)
    {
        if (!FormatosOperativos.TryParseUuidOpcional(FiltroProductoId, out var producto))
        {
            AvisarError("El identificador de producto del filtro no es válido.");
            return Task.CompletedTask;
        }

        return LeerAsync(
            token => Cliente.ConsultarCanalesPagoAsync(
                new ConsultarCanalesPagoSolicitud { ProductoId = producto },
                deadline: Plazo(),
                cancellationToken: token),
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                TablaCanales.Cargar(r.Canales.Select(c => new FilaTexto(
                    c.CanalId,
                    c.Codigo,
                    string.Join(" → ", c.OrdenImputacion.OrderBy(o => o.Orden).Select(o => $"{o.Orden}. {o.Componente}")),
                    string.Empty,
                    string.Empty,
                    c.CanalId)));
                AvisarExito($"Se encontraron {r.Canales.Count} canal(es) de pago.");
            },
            "No se pudieron consultar los canales de pago.",
            ct,
            TablaCanales.Limpiar);
    }

    [RelayCommand]
    private async Task ConfigurarCanalAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(CodigoCanal)
            || !FormatosOperativos.TryParseUuid(ProductoId, out var producto)
            || !FormatosOperativos.TryParseUuid(ResolucionId, out var resolucion))
        {
            AvisarError("Verifique código del canal, identificador del producto y identificador de la resolución.");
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
                ResumenCanal = $"Canal {r.Canal.Codigo} ({r.Canal.CanalId}) configurado con {r.Canal.OrdenImputacion.Count} posición(es).";
                AvisarExito("Canal de pago configurado.");
            },
            ct);
    }

    [RelayCommand]
    private async Task ValidarRolPagosAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(SocioId, out var socio)
            || !FormatosOperativos.TryParseUuid(AutorizacionArchivoId, out var archivo)
            || !FormatosOperativos.TryParseCentavos(RemuneracionTexto, out var remuneracion)
            || !FormatosOperativos.TryParseCentavos(DescuentoSolicitadoTexto, out var descuento))
        {
            AvisarError("Verifique identificador del socio, identificador del archivo de autorización escrita, remuneración y descuento solicitado.");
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
                AvisarExito("Descuento por rol de pagos validado.");
            },
            ct);
    }

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        CancelarConsultaActiva(ConsultarCanalesCommand);
    }

    protected override void AlLiberar()
    {
        CancelarConsultaActiva(ConsultarCanalesCommand);
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        FiltroProductoId = CodigoCanal = ProductoId = ResolucionId = ResumenCanal =
            SocioId = IdentificacionSocioBusqueda = NombreSocioEncontrado =
            AutorizacionArchivoId = RemuneracionTexto = DescuentoSolicitadoTexto = ResumenValidacionRol = string.Empty;
        OrdenImputacionTexto = "MORA, INTERES, CAPITAL";
        FiltroProductoSeleccionado = ProductosFiltroDisponibles.FirstOrDefault();
        ProductoSeleccionado = null;
        ResolucionSeleccionada = null;
        TablaCanales.Limpiar();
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
        var consultaTask = ConsultarCanalesCommand.CanExecute(null) ? ConsultarCanalesCommand.ExecuteAsync(null) : Task.CompletedTask;
        await Task.WhenAll(productosTask, organosTask, consultaTask);
        if (ct.IsCancellationRequested || !EsSesionVigente(version))
        {
            return;
        }

        var (productos, avisoProductos) = await productosTask.ConfigureAwait(false);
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

        var (_, resoluciones, avisoOrganos) = await organosTask.ConfigureAwait(false);
        ResolucionesDisponibles.Clear();
        foreach (var resolucion in resoluciones)
        {
            ResolucionesDisponibles.Add(resolucion);
        }

        ResolucionSeleccionada = !string.IsNullOrWhiteSpace(ResolucionId)
            ? ResolucionesDisponibles.FirstOrDefault(x => string.Equals(x.ResolucionId, ResolucionId, StringComparison.OrdinalIgnoreCase))
            : ResolucionesDisponibles.FirstOrDefault();

        var aviso = avisoProductos ?? avisoOrganos;
        if (!string.IsNullOrWhiteSpace(aviso))
        {
            PublicarAviso(TipoNotificacion.Advertencia, aviso);
        }
    }

    public sealed record OpcionFiltroProductoCanal(string ProductoId, string Etiqueta);
}
