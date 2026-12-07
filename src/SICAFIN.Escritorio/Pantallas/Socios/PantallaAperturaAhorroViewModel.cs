using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.D3;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Fila de una cuenta de ahorro abierta durante la sesión operativa.</summary>
public sealed record FilaCuentaAhorroAbierta(
    string CuentaAhorroId,
    string NumeroCuenta,
    string SocioId,
    string Estado,
    string SaldoDisponible,
    string FechaApertura);

/// <summary>Apertura de cuentas de ahorro a la vista para socios activos (SCRUM-42 / CU-D3.4).</summary>
public sealed partial class PantallaAperturaAhorroViewModel(CanalServicio canal)
    : PantallaEscrituraViewModel(canal), IPantalla
{
    private readonly List<FilaCuentaAhorroAbierta> _cuentasSesion = [];

    /// <inheritdoc />
    public string Titulo => "Apertura de cuenta de ahorro";

    /// <inheritdoc />
    public string Modulo => "Socios";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = ["d3.abrir_cuenta_de_ahorro"];

    internal override string RolRequerido => "SECRETARIO";

    /// <summary>Paginador local de cuentas abiertas en esta sesión (8 filas por hoja).</summary>
    public PaginadorLista<FilaCuentaAhorroAbierta> PaginadorCuentas { get; } = new(8);

    [ObservableProperty] public partial string SocioId { get; set; } = string.Empty;
    [ObservableProperty] public partial string DepositoInicialTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string TurnoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string DocumentoSoporte { get; set; } = string.Empty;
    [ObservableProperty] public partial FilaCuentaAhorroAbierta? CuentaSeleccionada { get; set; }
    [ObservableProperty] public partial string ResumenApertura { get; private set; } = string.Empty;

    partial void OnCuentaSeleccionadaChanged(FilaCuentaAhorroAbierta? value)
    {
        if (value is not null)
        {
            Canal.Operativo.UltimaCuentaAhorroId = value.CuentaAhorroId;
            Canal.Operativo.UltimoNumeroCuenta = value.NumeroCuenta;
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
            PublicarAviso(TipoNotificacion.Error, "Ingrese un UUID válido del socio y, si aplica, del turno de caja.");
            return Task.CompletedTask;
        }

        var solicitud = new AbrirCuentaDeAhorroSolicitud
        {
            SocioId = socio.ToString("D"),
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
                PublicarAviso(TipoNotificacion.Exito, r.YaExistia
                    ? $"El socio ya registraba la cuenta {c.NumeroCuenta}."
                    : $"Cuenta de ahorro {c.NumeroCuenta} abierta.");
            },
            ct);
    }

    protected override void AlLiberar() => CancelarConsultaActiva(AbrirCuentaCommand);

    protected override void LimpiarFormulario()
    {
        SocioId = DepositoInicialTexto = TurnoId = DocumentoSoporte = ResumenApertura = string.Empty;
        CuentaSeleccionada = null;
        _cuentasSesion.Clear();
        PaginadorCuentas.RefrescarFuente(_cuentasSesion);
    }
}
