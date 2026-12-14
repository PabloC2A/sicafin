using Grpc.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Socios;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

public sealed record OfertaApertura(string ProductoId, string VersionId, string Descripcion)
{
    public override string ToString() => Descripcion;
}

/// <summary>Formulario modal para abrir una cuenta de ahorro a la vista.</summary>
public sealed record FormularioAbrirCuentaAhorro(PantallaAperturaAhorroViewModel Pantalla);

/// <summary>Fila de una cuenta de ahorro abierta durante la sesión operativa.</summary>
public sealed record FilaCuentaAhorroAbierta(
    string CuentaAhorroId,
    string NumeroCuenta,
    string SocioId,
    string Estado,
    string SaldoDisponible,
    string FechaApertura);

/// <summary>Apertura de cuentas de ahorro a la vista para socios activos.</summary>
public sealed partial class PantallaAperturaAhorroViewModel(CanalServicio canal)
    : PantallaEscrituraViewModel(canal), IPantalla
{
    private readonly List<FilaCuentaAhorroAbierta> _cuentasSesion = [];

    /// <inheritdoc />
    public string Titulo => "Apertura de cuenta de ahorro";

    /// <inheritdoc />
    public string Modulo => "Ahorros";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.AbrirCuentaDeAhorro];


    /// <summary>Paginador local de cuentas abiertas en esta sesión (8 filas por hoja).</summary>
    public PaginadorLista<FilaCuentaAhorroAbierta> PaginadorCuentas { get; } = new(8);

    public IReadOnlyList<string> TiposIdentificacionBusqueda { get; } = ConsultasRapidasCanal.TiposIdentificacionBusqueda;
    [ObservableProperty] public partial string TipoIdentificacionBusqueda { get; set; } = "Cédula";
    [ObservableProperty] public partial string IdentificacionBusqueda { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenPrevioApertura), nameof(ResumenSocioSeleccionado))]
    public partial SocioRapidoEncontrado? SocioEncontrado { get; private set; }
    [ObservableProperty] public partial string AvisoBusquedaSocio { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenPrevioApertura), nameof(ResumenSocioSeleccionado))]
    public partial string SocioId { get; set; } = string.Empty;

    [ObservableProperty] public partial IReadOnlyList<OfertaApertura> Ofertas { get; private set; } = [];
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenPrevioApertura))]
    public partial OfertaApertura? OfertaSeleccionada { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenPrevioApertura))]
    public partial string DepositoInicialTexto { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenPrevioApertura), nameof(ResumenTurnoApertura))]
    public partial string TurnoId { get; set; } = string.Empty;

    [ObservableProperty] public partial string DocumentoSoporte { get; set; } = string.Empty;
    [ObservableProperty] public partial FilaCuentaAhorroAbierta? CuentaSeleccionada { get; set; }
    [ObservableProperty] public partial string ResumenApertura { get; private set; } = string.Empty;

    /// <summary>Resumen legible del socio titular seleccionado.</summary>
    public string ResumenSocioSeleccionado => SocioEncontrado is { EsSocio: true } s
        ? $"{s.NombreCompleto} · ID {s.Identificacion}"
        : !string.IsNullOrWhiteSpace(SocioId)
            ? "Socio seleccionado desde la sesión."
            : "Busque arriba al socio por identificación o presione Precargar.";

    /// <summary>Resumen legible del turno operativo para depósito inicial.</summary>
    public string ResumenTurnoApertura => !string.IsNullOrWhiteSpace(TurnoId) || !string.IsNullOrWhiteSpace(Canal.Operativo.TurnoActivoId)
        ? "Turno operativo activo listo en esta sesión."
        : "Si no registra depósito inicial, no requiere turno abierto.";

    /// <summary>Vista previa legible de la apertura antes de confirmar.</summary>
    public string ResumenPrevioApertura
    {
        get
        {
            var titular = SocioEncontrado is { } s
                ? $"{s.NombreCompleto} ({s.Identificacion})"
                : string.IsNullOrWhiteSpace(SocioId) ? "Titular sin seleccionar" : SocioId.Trim();
            var deposito = FormatosOperativos.TryParseCentavos(DepositoInicialTexto, out var centavos, permitirCero: true)
                ? FormatosOperativos.FormatearDolares(centavos)
                : FormatosOperativos.FormatearDolares(0);
            var caja = string.IsNullOrWhiteSpace(TurnoId) ? "Sin turno indicado" : $"Turno {TurnoId.Trim()}";
            return $"Titular: {titular} · {OfertaSeleccionada?.Descripcion ?? "Seleccione un producto"} · Depósito inicial: {deposito} · {caja}";
        }
    }

    partial void OnCuentaSeleccionadaChanged(FilaCuentaAhorroAbierta? value)
    {
        if (value is not null)
        {
            Canal.Operativo.UltimaCuentaAhorroId = value.CuentaAhorroId;
            Canal.Operativo.UltimoNumeroCuenta = value.NumeroCuenta;
        }
    }

    [RelayCommand]
    private async Task AbrirFormularioAperturaAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        PrecargarDesdeSesion();
        OfertaSeleccionada = null;
        Ofertas = [];
        AbrirModalFlotante(new FormularioAbrirCuentaAhorro(this), 640);
        try
        {
            using var llamada = Canal.Cliente<ServicioSocios.ServicioSociosClient>()
                .ListarOfertasAhorroAsync(new ListarOfertasAhorroSolicitud(), deadline: Plazo(), cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync;
            ct.ThrowIfCancellationRequested();
            if (respuesta.Error is { } error)
            {
                PublicarAviso(TipoNotificacion.Error, error.Mensaje, error.Codigo);
                NotificarErrorSesion(error.Codigo);
                return;
            }

            Ofertas = respuesta.Ofertas.Select(o => new OfertaApertura(o.ProductoId, o.VersionProductoId,
                $"{o.Codigo} · {o.Nombre} · saldo mínimo {FormatosOperativos.FormatearDolares(o.SaldoMinimoCentavos)}" +
                (o.Retirable ? string.Empty : " · sin retiro a la vista"))).ToArray();
            if (Ofertas.Count == 1)
            {
                OfertaSeleccionada = Ofertas[0];
            }
            else if (Ofertas.Count == 0)
            {
                PublicarAviso(TipoNotificacion.Error, "No hay productos de ahorro en oferta para la fecha operativa.");
            }
        }
        catch (RpcException) when (ct.IsCancellationRequested)
        {
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (RpcException)
        {
            PublicarAviso(TipoNotificacion.Error, "No se pudo consultar las ofertas. Vuelva a abrir el formulario.");
        }
    }

    [RelayCommand]
    private async Task BuscarSocioAsync(CancellationToken ct)
    {
        if (UsuarioActualId is null)
        {
            return;
        }

        var (socio, aviso) = await ConsultasRapidasCanal.BuscarPersonaPorIdentificacionAsync(
            Canal,
            TipoIdentificacionBusqueda,
            IdentificacionBusqueda,
            Plazo(),
            ct);
        SocioEncontrado = socio;
        AvisoBusquedaSocio = aviso ?? string.Empty;
        if (socio is not null)
        {
            if (socio.EsSocio)
            {
                SocioId = socio.SocioId!;
                Canal.Operativo.UltimoSocioId = socio.SocioId!;
            }
            else
            {
                AvisoBusquedaSocio = "La persona encontrada aún no está admitida como socio. Registre primero su admisión.";
            }
        }

        OnPropertyChanged(nameof(ResumenPrevioApertura));
    }

    [RelayCommand]
    private void FijarDepositoInicial(string? monto)
    {
        if (!string.IsNullOrWhiteSpace(monto))
        {
            DepositoInicialTexto = monto;
        }
    }

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        if (!string.IsNullOrWhiteSpace(Canal.Operativo.UltimoSocioId))
        {
            SocioId = Canal.Operativo.UltimoSocioId;
        }

        if (!string.IsNullOrWhiteSpace(Canal.Operativo.TurnoActivoId))
        {
            TurnoId = Canal.Operativo.TurnoActivoId;
        }
    }

    [RelayCommand]
    private Task AbrirCuentaAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return Task.CompletedTask;
        }

        var socioTexto = string.IsNullOrWhiteSpace(SocioId) ? Canal.Operativo.UltimoSocioId : SocioId;
        var turnoTexto = string.IsNullOrWhiteSpace(TurnoId) ? Canal.Operativo.TurnoActivoId : TurnoId;
        if (!FormatosOperativos.TryParseUuid(socioTexto, out var socio)
            || !FormatosOperativos.TryParseUuidOpcional(turnoTexto, out var turnoId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese un identificador válido del socio y, si aplica, del turno de caja.");
            return Task.CompletedTask;
        }

        if (OfertaSeleccionada is not { } oferta)
        {
            PublicarAviso(TipoNotificacion.Error, "Seleccione un producto de ahorro vigente.");
            return Task.CompletedTask;
        }

        var solicitud = new AbrirCuentaDeAhorroSolicitud
        {
            SocioId = socio.ToString("D"),
            ProductoId = oferta.ProductoId,
            VersionEsperadaId = oferta.VersionId,
            TurnoId = turnoId,
            DocumentoSoporte = DocumentoSoporte.Trim(),
        };
        if (!string.IsNullOrWhiteSpace(DepositoInicialTexto))
        {
            if (!FormatosOperativos.TryParseCentavos(DepositoInicialTexto, out var depositoCentavos, permitirCero: true))
            {
                PublicarAviso(TipoNotificacion.Error, "El depósito inicial debe ser un monto válido en dólares.");
                return Task.CompletedTask;
            }

            solicitud.DepositoInicialCentavos = depositoCentavos;
        }

        return EjecutarEscrituraAsync(
            "D3.AbrirCuentaDeAhorro",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioSocios.ServicioSociosClient>()
                    .AbrirCuentaDeAhorroAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Cuenta is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo abrir la cuenta de ahorro." },
            r =>
            {
                var c = r.Cuenta!;
                Canal.Operativo.UltimoSocioId = c.SocioId;
                Canal.Operativo.UltimaCuentaAhorroId = c.CuentaAhorroId;
                Canal.Operativo.UltimoNumeroCuenta = c.NumeroCuenta;
                var fila = new FilaCuentaAhorroAbierta(
                    c.CuentaAhorroId,
                    c.NumeroCuenta,
                    c.SocioId,
                    c.Estado,
                    FormatosOperativos.FormatearDolares(c.SaldoDisponibleCentavos),
                    c.FechaApertura);
                if (_cuentasSesion.All(item => item.CuentaAhorroId != fila.CuentaAhorroId))
                {
                    _cuentasSesion.Insert(0, fila);
                    PaginadorCuentas.RefrescarFuente(_cuentasSesion);
                }

                var detalleDeposito = r.DepositoInicial is { } dep
                    ? $" · Depósito inicial {FormatosOperativos.FormatearDolares(dep.MontoCentavos)} (Comp. {dep.Comprobante})"
                        + (dep.RequiereFormularioLicitud ? " · Requiere formulario de licitud" : string.Empty)
                    : string.Empty;
                ResumenApertura = $"Cuenta {c.NumeroCuenta} ({c.Estado}) · Saldo {fila.SaldoDisponible}{detalleDeposito}";
                CerrarFormularioFlotanteAlExito();
                PublicarAviso(TipoNotificacion.Exito, r.YaExistia
                    ? $"El socio ya registraba la cuenta {c.NumeroCuenta}."
                    : $"Cuenta de ahorro {c.NumeroCuenta} abierta.");
            },
            ct);
    }

    protected override void AlLiberar()
    {
        CancelarConsultaActiva(AbrirFormularioAperturaCommand);
        CancelarConsultaActiva(BuscarSocioCommand);
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        SocioEncontrado = null;
        AvisoBusquedaSocio = IdentificacionBusqueda = string.Empty;
        TipoIdentificacionBusqueda = "Cédula";
        OfertaSeleccionada = null;
        Ofertas = [];
        SocioId = DepositoInicialTexto = TurnoId = DocumentoSoporte = ResumenApertura = string.Empty;
        CuentaSeleccionada = null;
        _cuentasSesion.Clear();
        PaginadorCuentas.RefrescarFuente(_cuentasSesion);
    }
}
