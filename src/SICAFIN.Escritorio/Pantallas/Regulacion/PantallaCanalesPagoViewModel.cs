using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Regulacion;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Contratos.Comun;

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

    // Consulta
    [ObservableProperty] public partial string FiltroProductoId { get; set; } = string.Empty;

    // Configurar canal
    [ObservableProperty] public partial string CodigoCanal { get; set; } = string.Empty;
    [ObservableProperty] public partial string ProductoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string OrdenImputacionTexto { get; set; } = "MORA, INTERES, CAPITAL";
    [ObservableProperty] public partial string ResolucionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenCanal { get; private set; } = string.Empty;

    // Validación rol de pagos
    [ObservableProperty] public partial string SocioId { get; set; } = string.Empty;
    [ObservableProperty] public partial string AutorizacionArchivoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string RemuneracionTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string DescuentoSolicitadoTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenValidacionRol { get; private set; } = string.Empty;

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
            SocioId = AutorizacionArchivoId = RemuneracionTexto = DescuentoSolicitadoTexto = ResumenValidacionRol = string.Empty;
        OrdenImputacionTexto = "MORA, INTERES, CAPITAL";
        TablaCanales.Limpiar();
    }

    protected override Task CargarInicialAlAbrirAsync(CancellationToken ct) =>
        ConsultarCanalesCommand.CanExecute(null) ? ConsultarCanalesCommand.ExecuteAsync(null) : Task.CompletedTask;
}
