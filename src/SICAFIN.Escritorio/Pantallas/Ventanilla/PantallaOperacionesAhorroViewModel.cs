using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.D1;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Depósitos, retiros y transferencias entre cuentas de ahorro desde ventanilla (CU-D1.2, CU-D1.3 y CU-D1.9).</summary>
public sealed partial class PantallaOperacionesAhorroViewModel(CanalServicio canal)
    : PantallaEscrituraViewModel(canal), IPantalla
{
    /// <inheritdoc />
    public string Titulo => "Depósitos, retiros y transferencias";

    /// <inheritdoc />
    public string Modulo => "Caja y ventanilla";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } =
    [
        "d1.depositar_ahorro",
        "d1.retirar_ahorro",
        "d1.transferir_entre_cuentas",
    ];

    internal override string RolRequerido => "CAJERO";

    [ObservableProperty] public partial int IndicePestana { get; set; }
    [ObservableProperty] public partial bool PuedeDepositar { get; private set; } = true;
    [ObservableProperty] public partial bool PuedeRetirar { get; private set; } = true;
    [ObservableProperty] public partial bool PuedeTransferir { get; private set; } = true;

    // --- Depósito ---
    [ObservableProperty] public partial string CuentaDeposito { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenCuentaDeposito { get; private set; } = string.Empty;
    [ObservableProperty] public partial string MontoDepositoTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string TurnoDepositoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string DocumentoDeposito { get; set; } = string.Empty;
    [ObservableProperty] public partial string BeneficiarioDeposito { get; set; } = string.Empty;
    [ObservableProperty] public partial string OrigenFondosDeposito { get; set; } = string.Empty;
    [ObservableProperty] public partial string DestinoFondosDeposito { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenResultadoDeposito { get; private set; } = string.Empty;

    // --- Retiro ---
    [ObservableProperty] public partial string CuentaRetiro { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenCuentaRetiro { get; private set; } = string.Empty;
    [ObservableProperty] public partial string MontoRetiroTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string TurnoRetiroId { get; set; } = string.Empty;
    [ObservableProperty] public partial string DocumentoRetiro { get; set; } = string.Empty;
    [ObservableProperty] public partial string SolicitudAprobacionRetiroId { get; set; } = string.Empty;
    [ObservableProperty] public partial string AprobadoPorRetiro { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenResultadoRetiro { get; private set; } = string.Empty;

    // --- Transferencia ---
    [ObservableProperty] public partial string CuentaOrigen { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenCuentaOrigen { get; private set; } = string.Empty;
    [ObservableProperty] public partial string CuentaDestino { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenCuentaDestino { get; private set; } = string.Empty;
    [ObservableProperty] public partial string MontoTransferenciaTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string DocumentoTransferencia { get; set; } = string.Empty;
    [ObservableProperty] public partial string SolicitudAprobacionTransferenciaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string AprobadoPorTransferencia { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenResultadoTransferencia { get; private set; } = string.Empty;

    internal void EstablecerAutorizacion(bool puedeDepositar, bool puedeRetirar, bool puedeTransferir)
    {
        PuedeDepositar = puedeDepositar;
        PuedeRetirar = puedeRetirar;
        PuedeTransferir = puedeTransferir;
        IndicePestana = puedeDepositar ? 0 : puedeRetirar ? 1 : 2;
    }

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        var turno = Canal.Operativo.TurnoActivoId ?? string.Empty;
        if (turno.Length > 0)
        {
            TurnoDepositoId = turno;
            TurnoRetiroId = turno;
        }

        var cuenta = Canal.Operativo.UltimoNumeroCuenta ?? Canal.Operativo.UltimaCuentaAhorroId ?? string.Empty;
        if (cuenta.Length > 0)
        {
            if (string.IsNullOrWhiteSpace(CuentaDeposito))
            {
                CuentaDeposito = cuenta;
            }

            if (string.IsNullOrWhiteSpace(CuentaRetiro))
            {
                CuentaRetiro = cuenta;
            }

            if (string.IsNullOrWhiteSpace(CuentaOrigen))
            {
                CuentaOrigen = cuenta;
            }
        }

        if (!string.IsNullOrWhiteSpace(Canal.Operativo.UltimaSolicitudAprobacionId))
        {
            SolicitudAprobacionRetiroId = Canal.Operativo.UltimaSolicitudAprobacionId;
            SolicitudAprobacionTransferenciaId = Canal.Operativo.UltimaSolicitudAprobacionId;
        }
    }

    [RelayCommand]
    private Task ConsultarCuentaDepositoAsync(CancellationToken ct)
    {
        var entrada = ResolverCuenta(CuentaDeposito);
        if (entrada.Length == 0)
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese el número o UUID de la cuenta para consultar.");
            return Task.CompletedTask;
        }

        CuentaDeposito = entrada;
        var esUuid = FormatosOperativos.TryParseUuid(entrada, out _);
        return EjecutarConsultaAsync(
            () => UsuarioActualId is not null && PuedeEditar && PuedeDepositar,
            async token =>
            {
                var sol = esUuid
                    ? new ConsultarCuentaDepositoSolicitud { CuentaAhorroId = entrada }
                    : new ConsultarCuentaDepositoSolicitud { NumeroCuenta = entrada };
                using var llamada = Canal.Cliente<ServicioVentanilla.ServicioVentanillaClient>()
                    .ConsultarCuentaDepositoAsync(sol, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                Canal.Operativo.UltimaCuentaAhorroId = r.CuentaAhorroId;
                Canal.Operativo.UltimoNumeroCuenta = r.NumeroCuenta;
                ResumenCuentaDeposito = $"{r.NombreTitular} ({r.IdentificacionTitular}) · Cuenta {r.NumeroCuenta} ({r.EstadoCuenta}) · "
                    + $"Disponible {FormatosOperativos.FormatearDolares(r.SaldoDisponible?.Centavos ?? 0)}";
            },
            () => ResumenCuentaDeposito = string.Empty,
            static () => false,
            "No se pudo consultar la cuenta para depósito.",
            ct);
    }

    [RelayCommand]
    private Task DepositarAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeDepositar)
        {
            return Task.CompletedTask;
        }

        var cuentaTexto = ResolverCuenta(CuentaDeposito);
        var turnoTexto = string.IsNullOrWhiteSpace(TurnoDepositoId) ? Canal.Operativo.TurnoActivoId : TurnoDepositoId;
        if (cuentaTexto.Length == 0
            || !FormatosOperativos.TryParseCentavos(MontoDepositoTexto, out var montoCentavos)
            || !FormatosOperativos.TryParseUuidOpcional(turnoTexto, out var turnoId))
        {
            PublicarAviso(TipoNotificacion.Error, "Indique cuenta, monto positivo y un UUID válido de turno (si aplica).");
            return Task.CompletedTask;
        }

        var solicitud = new DepositarAhorroSolicitud
        {
            Monto = new Dinero { Centavos = montoCentavos },
            TurnoId = turnoId,
            Naturaleza = "C",
            DocumentoSoporte = DocumentoDeposito.Trim(),
        };
        AsignarCuenta(cuentaTexto, id => solicitud.CuentaAhorroId = id, num => solicitud.NumeroCuenta = num);

        if (!string.IsNullOrWhiteSpace(BeneficiarioDeposito) || !string.IsNullOrWhiteSpace(OrigenFondosDeposito))
        {
            solicitud.FormularioLicitud = new FormularioLicitudDepositoContrato
            {
                BeneficiarioFinal = BeneficiarioDeposito.Trim(),
                OrigenFondos = OrigenFondosDeposito.Trim(),
                DestinoFondos = DestinoFondosDeposito.Trim(),
                Forma = "EFECTIVO",
            };
        }

        return EjecutarEscrituraAsync(
            "D1.DepositarAhorro",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioVentanilla.ServicioVentanillaClient>()
                    .DepositarAhorroAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito ? null : r.Error ?? new Error { Mensaje = "No se pudo registrar el depósito." },
            r =>
            {
                Canal.Operativo.UltimaCuentaAhorroId = r.CuentaAhorroId;
                Canal.Operativo.UltimoNumeroCuenta = r.NumeroCuenta;
                var alerta = r.AlertaRegimenArranque ? " · Alerta régimen de arranque" : string.Empty;
                ResumenResultadoDeposito = $"Comp. {r.Comprobante} · Asiento {r.NumeroAsiento} · Saldo resultante {FormatosOperativos.FormatearDolares(r.SaldoResultante?.Centavos ?? 0)}{alerta}";
                PublicarAviso(TipoNotificacion.Exito, $"Depósito confirmado · Comprobante {r.Comprobante}.");
            },
            ct);
    }

    [RelayCommand]
    private Task ConsultarCuentaRetiroAsync(CancellationToken ct)
    {
        var entrada = ResolverCuenta(CuentaRetiro);
        if (entrada.Length == 0)
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese el número o UUID de la cuenta para consultar disponibilidad de retiro.");
            return Task.CompletedTask;
        }

        CuentaRetiro = entrada;
        var esUuid = FormatosOperativos.TryParseUuid(entrada, out _);
        return EjecutarConsultaAsync(
            () => UsuarioActualId is not null && PuedeEditar && PuedeRetirar,
            async token =>
            {
                var sol = esUuid
                    ? new ConsultarCuentaRetiroSolicitud { CuentaAhorroId = entrada }
                    : new ConsultarCuentaRetiroSolicitud { NumeroCuenta = entrada };
                using var llamada = Canal.Cliente<ServicioVentanilla.ServicioVentanillaClient>()
                    .ConsultarCuentaRetiroAsync(sol, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                Canal.Operativo.UltimaCuentaAhorroId = r.CuentaAhorroId;
                Canal.Operativo.UltimoNumeroCuenta = r.NumeroCuenta;
                ResumenCuentaRetiro = FormatearResumenDisponibilidad(r);
            },
            () => ResumenCuentaRetiro = string.Empty,
            static () => false,
            "No se pudo consultar la cuenta para retiro.",
            ct);
    }

    [RelayCommand]
    private Task RetirarAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeRetirar)
        {
            return Task.CompletedTask;
        }

        var cuentaTexto = ResolverCuenta(CuentaRetiro);
        var turnoTexto = string.IsNullOrWhiteSpace(TurnoRetiroId) ? Canal.Operativo.TurnoActivoId : TurnoRetiroId;
        if (cuentaTexto.Length == 0
            || !FormatosOperativos.TryParseCentavos(MontoRetiroTexto, out var montoCentavos)
            || !FormatosOperativos.TryParseUuidOpcional(turnoTexto, out var turnoId)
            || !FormatosOperativos.TryParseUuidOpcional(SolicitudAprobacionRetiroId, out var solAprobId)
            || !FormatosOperativos.TryParseUuidOpcional(AprobadoPorRetiro, out var aprobadoPor))
        {
            PublicarAviso(TipoNotificacion.Error, "Verifique la cuenta, el monto positivo de retiro y los UUID opcionales.");
            return Task.CompletedTask;
        }

        var solicitud = new RetirarAhorroSolicitud
        {
            Monto = new Dinero { Centavos = montoCentavos },
            TurnoId = turnoId,
            Naturaleza = "D",
            DocumentoSoporte = DocumentoRetiro.Trim(),
            SolicitudAprobacionId = solAprobId,
            AprobadoPor = aprobadoPor,
        };
        AsignarCuenta(cuentaTexto, id => solicitud.CuentaAhorroId = id, num => solicitud.NumeroCuenta = num);

        return EjecutarEscrituraAsync(
            "D1.RetirarAhorro",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioVentanilla.ServicioVentanillaClient>()
                    .RetirarAhorroAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito ? null : r.Error ?? new Error { Mensaje = "No se pudo procesar el retiro." },
            r =>
            {
                if (r.PendienteDobleFirma)
                {
                    Canal.Operativo.UltimaSolicitudAprobacionId = r.SolicitudAprobacionId;
                    SolicitudAprobacionRetiroId = r.SolicitudAprobacionId;
                    ResumenResultadoRetiro = $"Pendiente doble firma · Solicitud {r.SolicitudAprobacionId}";
                    PublicarAviso(TipoNotificacion.Advertencia, $"Retiro pendiente de autorización (solicitud {r.SolicitudAprobacionId}).");
                    return;
                }

                ResumenResultadoRetiro = $"Comp. {r.Comprobante} · Asiento {r.NumeroAsiento} · Saldo resultante {FormatosOperativos.FormatearDolares(r.SaldoResultante?.Centavos ?? 0)}";
                PublicarAviso(TipoNotificacion.Exito, $"Retiro confirmado · Comprobante {r.Comprobante}.");
            },
            ct);
    }

    [RelayCommand]
    private Task ConsultarOrigenTransferenciaAsync(CancellationToken ct) =>
        ConsultarTransferenciaInternoAsync(CuentaOrigen, r =>
        {
            CuentaOrigen = r.NumeroCuenta;
            ResumenCuentaOrigen = FormatearResumenDisponibilidad(r);
        }, () => ResumenCuentaOrigen = string.Empty, ct);

    [RelayCommand]
    private Task ConsultarDestinoTransferenciaAsync(CancellationToken ct) =>
        ConsultarTransferenciaInternoAsync(CuentaDestino, r =>
        {
            CuentaDestino = r.NumeroCuenta;
            ResumenCuentaDestino = FormatearResumenDisponibilidad(r);
        }, () => ResumenCuentaDestino = string.Empty, ct);

    private Task ConsultarTransferenciaInternoAsync(
        string cuenta,
        Action<ConsultarCuentaRetiroRespuesta> alEncontrar,
        Action limpiar,
        CancellationToken ct)
    {
        var entrada = cuenta.Trim();
        if (entrada.Length == 0)
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese el número o UUID de la cuenta.");
            return Task.CompletedTask;
        }

        var esUuid = FormatosOperativos.TryParseUuid(entrada, out _);
        return EjecutarConsultaAsync(
            () => UsuarioActualId is not null && PuedeEditar && PuedeTransferir,
            async token =>
            {
                var sol = esUuid
                    ? new ConsultarCuentaTransferenciaSolicitud { CuentaAhorroId = entrada }
                    : new ConsultarCuentaTransferenciaSolicitud { NumeroCuenta = entrada };
                using var llamada = Canal.Cliente<ServicioVentanilla.ServicioVentanillaClient>()
                    .ConsultarCuentaTransferenciaAsync(sol, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito,
            static r => r.Error,
            alEncontrar,
            limpiar,
            static () => false,
            "No se pudo consultar la cuenta para transferencia.",
            ct);
    }

    [RelayCommand]
    private Task TransferirAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeTransferir)
        {
            return Task.CompletedTask;
        }

        var origen = CuentaOrigen.Trim();
        var destino = CuentaDestino.Trim();
        if (origen.Length == 0 || destino.Length == 0
            || !FormatosOperativos.TryParseCentavos(MontoTransferenciaTexto, out var montoCentavos)
            || !FormatosOperativos.TryParseUuidOpcional(SolicitudAprobacionTransferenciaId, out var solAprobId)
            || !FormatosOperativos.TryParseUuidOpcional(AprobadoPorTransferencia, out var aprobadoPor))
        {
            PublicarAviso(TipoNotificacion.Error, "Indique cuenta origen, cuenta destino y monto positivo válido.");
            return Task.CompletedTask;
        }

        var solicitud = new TransferirEntreCuentasSolicitud
        {
            Monto = new Dinero { Centavos = montoCentavos },
            DocumentoSoporte = DocumentoTransferencia.Trim(),
            SolicitudAprobacionId = solAprobId,
            AprobadoPor = aprobadoPor,
        };
        AsignarCuenta(origen, id => solicitud.CuentaOrigenId = id, num => solicitud.NumeroCuentaOrigen = num);
        AsignarCuenta(destino, id => solicitud.CuentaDestinoId = id, num => solicitud.NumeroCuentaDestino = num);

        return EjecutarEscrituraAsync(
            "D1.TransferirEntreCuentas",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioVentanilla.ServicioVentanillaClient>()
                    .TransferirEntreCuentasAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito ? null : r.Error ?? new Error { Mensaje = "No se pudo transferir entre cuentas." },
            r =>
            {
                if (r.PendienteDobleFirma)
                {
                    Canal.Operativo.UltimaSolicitudAprobacionId = r.SolicitudAprobacionId;
                    SolicitudAprobacionTransferenciaId = r.SolicitudAprobacionId;
                    ResumenResultadoTransferencia = $"Pendiente doble firma · Solicitud {r.SolicitudAprobacionId}";
                    PublicarAviso(TipoNotificacion.Advertencia, $"Transferencia pendiente de doble firma (solicitud {r.SolicitudAprobacionId}).");
                    return;
                }

                ResumenResultadoTransferencia = $"Comp. {r.Comprobante} · Asiento {r.NumeroAsiento} · "
                    + $"Origen {FormatosOperativos.FormatearDolares(r.SaldoOrigenResultante?.Centavos ?? 0)} · "
                    + $"Destino {FormatosOperativos.FormatearDolares(r.SaldoDestinoResultante?.Centavos ?? 0)}";
                PublicarAviso(TipoNotificacion.Exito, $"Transferencia confirmada · Comprobante {r.Comprobante}.");
            },
            ct);
    }

    private string ResolverCuenta(string entrada) =>
        string.IsNullOrWhiteSpace(entrada)
            ? Canal.Operativo.UltimoNumeroCuenta ?? Canal.Operativo.UltimaCuentaAhorroId ?? string.Empty
            : entrada.Trim();

    private static void AsignarCuenta(string valor, Action<string> setId, Action<string> setNumero)
    {
        if (FormatosOperativos.TryParseUuid(valor, out var uuid))
        {
            setId(uuid.ToString("D"));
        }
        else
        {
            setNumero(valor);
        }
    }

    private static string FormatearResumenDisponibilidad(ConsultarCuentaRetiroRespuesta r) =>
        $"{r.NombreTitular} · {r.NumeroCuenta} ({r.EstadoCuenta}) · Contable {FormatosOperativos.FormatearDolares(r.SaldoContable?.Centavos ?? 0)} · "
        + $"Bloqueado {FormatosOperativos.FormatearDolares(r.SaldoBloqueado?.Centavos ?? 0)} · "
        + $"Máx. retirable {FormatosOperativos.FormatearDolares(r.MontoMaximoRetirable?.Centavos ?? 0)}";

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        CancelarConsultaActiva(
            ConsultarCuentaDepositoCommand,
            ConsultarCuentaRetiroCommand,
            ConsultarOrigenTransferenciaCommand,
            ConsultarDestinoTransferenciaCommand);
    }

    protected override void AlLiberar()
    {
        CancelarConsultaActiva(
            ConsultarCuentaDepositoCommand,
            ConsultarCuentaRetiroCommand,
            ConsultarOrigenTransferenciaCommand,
            ConsultarDestinoTransferenciaCommand);
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        CuentaDeposito = ResumenCuentaDeposito = MontoDepositoTexto = TurnoDepositoId = DocumentoDeposito =
            BeneficiarioDeposito = OrigenFondosDeposito = DestinoFondosDeposito = ResumenResultadoDeposito = string.Empty;
        CuentaRetiro = ResumenCuentaRetiro = MontoRetiroTexto = TurnoRetiroId = DocumentoRetiro =
            SolicitudAprobacionRetiroId = AprobadoPorRetiro = ResumenResultadoRetiro = string.Empty;
        CuentaOrigen = ResumenCuentaOrigen = CuentaDestino = ResumenCuentaDestino = MontoTransferenciaTexto =
            DocumentoTransferencia = SolicitudAprobacionTransferenciaId = AprobadoPorTransferencia =
            ResumenResultadoTransferencia = string.Empty;
    }
}
