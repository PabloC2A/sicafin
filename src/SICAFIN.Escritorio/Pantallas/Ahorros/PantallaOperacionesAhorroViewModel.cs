using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.CajaOperativa;
using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Depósitos, retiros y transferencias entre cuentas de ahorro desde ventanilla.</summary>
public sealed partial class PantallaOperacionesAhorroViewModel(CanalServicio canal)
    : PantallaConConfirmacionViewModel(canal), IPantalla
{
    private string? _cuentaDepositoConfirmada;
    private string? _cuentaRetiroConfirmada;
    private string? _cuentaOrigenConfirmada;
    private string? _cuentaDestinoConfirmada;

    partial void OnCuentaDepositoChanged(string value) => InvalidarCuentaDeposito();
    partial void OnCuentaRetiroChanged(string value) => InvalidarCuentaRetiro();
    partial void OnCuentaOrigenChanged(string value) => InvalidarCuentaOrigen();
    partial void OnCuentaDestinoChanged(string value) => InvalidarCuentaDestino();

    private void InvalidarCuentaDeposito()
    {
        CancelarConfirmacion();
        _cuentaDepositoConfirmada = null;
        ResumenCuentaDeposito = string.Empty;
    }

    private void InvalidarCuentaRetiro()
    {
        CancelarConfirmacion();
        _cuentaRetiroConfirmada = null;
        ResumenCuentaRetiro = string.Empty;
    }

    private void InvalidarCuentaOrigen()
    {
        CancelarConfirmacion();
        _cuentaOrigenConfirmada = null;
        ResumenCuentaOrigen = string.Empty;
    }

    private void InvalidarCuentaDestino()
    {
        CancelarConfirmacion();
        _cuentaDestinoConfirmada = null;
        ResumenCuentaDestino = string.Empty;
    }

    /// <inheritdoc />
    public string Titulo => "Depósitos, retiros y transferencias";

    /// <inheritdoc />
    public string Modulo => "Caja y ventanilla";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } =
    [
        CatalogoPermisos.DepositarAhorro,
        CatalogoPermisos.RetirarAhorro,
        CatalogoPermisos.TransferirEntreCuentas,
    ];


    public ObservableCollection<OpcionUsuarioCatalogo> SupervisoresDisponibles { get; } =
        [new OpcionUsuarioCatalogo(string.Empty, "Sin supervisor asignado")];

    [ObservableProperty] public partial int IndicePestana { get; set; }
    [ObservableProperty] public partial bool PuedeDepositar { get; private set; } = true;
    [ObservableProperty] public partial bool PuedeRetirar { get; private set; } = true;
    [ObservableProperty] public partial bool PuedeTransferir { get; private set; } = true;

    // --- Depósito ---
    [ObservableProperty] public partial string CuentaDeposito { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenCuentaDeposito { get; private set; } = string.Empty;
    [ObservableProperty] public partial string MontoDepositoTexto { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenTurnoDeposito))]
    public partial string TurnoDepositoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string DocumentoDeposito { get; set; } = string.Empty;
    [ObservableProperty] public partial string BeneficiarioDeposito { get; set; } = string.Empty;
    [ObservableProperty] public partial string OrigenFondosDeposito { get; set; } = string.Empty;
    [ObservableProperty] public partial string DestinoFondosDeposito { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenResultadoDeposito { get; private set; } = string.Empty;

    // --- Retiro ---
    [ObservableProperty] public partial string CuentaRetiro { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenCuentaRetiro { get; private set; } = string.Empty;
    [ObservableProperty] public partial string MontoRetiroTexto { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenTurnoRetiro))]
    public partial string TurnoRetiroId { get; set; } = string.Empty;
    [ObservableProperty] public partial string DocumentoRetiro { get; set; } = string.Empty;
    [ObservableProperty] public partial string BeneficiarioRetiro { get; set; } = string.Empty;
    [ObservableProperty] public partial string OrigenFondosRetiro { get; set; } = string.Empty;
    [ObservableProperty] public partial string DestinoFondosRetiro { get; set; } = string.Empty;
    [ObservableProperty] public partial string ArchivoLicitudRetiroId { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenAprobacionRetiro))]
    public partial string SolicitudAprobacionRetiroId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionUsuarioCatalogo? SupervisorRetiroSeleccionado { get; set; }
    [ObservableProperty] public partial string AprobadoPorRetiro { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenResultadoRetiro { get; private set; } = string.Empty;

    // --- Transferencia ---
    [ObservableProperty] public partial string CuentaOrigen { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenCuentaOrigen { get; private set; } = string.Empty;
    [ObservableProperty] public partial string CuentaDestino { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenCuentaDestino { get; private set; } = string.Empty;
    [ObservableProperty] public partial string MontoTransferenciaTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string DocumentoTransferencia { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenAprobacionTransferencia))]
    public partial string SolicitudAprobacionTransferenciaId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionUsuarioCatalogo? SupervisorTransferenciaSeleccionado { get; set; }
    [ObservableProperty] public partial string AprobadoPorTransferencia { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenResultadoTransferencia { get; private set; } = string.Empty;

    public string ResumenTurnoDeposito => !string.IsNullOrWhiteSpace(TurnoDepositoId) || !string.IsNullOrWhiteSpace(Canal.Operativo.TurnoActivoId)
        ? "Turno operativo activo listo en esta sesión."
        : "Se utilizará el turno abierto de su usuario.";

    public string ResumenTurnoRetiro => !string.IsNullOrWhiteSpace(TurnoRetiroId) || !string.IsNullOrWhiteSpace(Canal.Operativo.TurnoActivoId)
        ? "Turno operativo activo listo en esta sesión."
        : "Se utilizará el turno abierto de su usuario.";

    public string ResumenAprobacionRetiro => string.IsNullOrWhiteSpace(SolicitudAprobacionRetiroId)
        ? "Sin solicitud de doble firma vinculada."
        : "Solicitud de doble firma vinculada desde la sesión.";

    public string ResumenAprobacionTransferencia => string.IsNullOrWhiteSpace(SolicitudAprobacionTransferenciaId)
        ? "Sin solicitud de doble firma vinculada."
        : "Solicitud de doble firma vinculada desde la sesión.";

    partial void OnSupervisorRetiroSeleccionadoChanged(OpcionUsuarioCatalogo? value) =>
        AprobadoPorRetiro = value?.UsuarioId ?? string.Empty;

    partial void OnSupervisorTransferenciaSeleccionadoChanged(OpcionUsuarioCatalogo? value) =>
        AprobadoPorTransferencia = value?.UsuarioId ?? string.Empty;

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        PrecargarDesdeSesion();
        var (usuarios, _) = await ConsultasRapidasCanal.ListarUsuariosActivosAsync(Canal, Plazo(), ct);
        SupervisoresDisponibles.Clear();
        SupervisoresDisponibles.Add(new OpcionUsuarioCatalogo(string.Empty, "Sin supervisor asignado"));
        foreach (var usuario in usuarios)
        {
            SupervisoresDisponibles.Add(usuario);
        }

        SupervisorRetiroSeleccionado = SupervisoresDisponibles[0];
        SupervisorTransferenciaSeleccionado = SupervisoresDisponibles[0];
    }

    /// <summary>Aplica la cuenta elegida en el padrón sin ejecutar una operación financiera.</summary>
    internal void AplicarCuentaDesdePadron(string cuentaId, string numeroCuenta)
    {
        if (string.IsNullOrWhiteSpace(cuentaId) || string.IsNullOrWhiteSpace(numeroCuenta))
        {
            return;
        }

        CancelarConfirmacion();
        CuentaDeposito = CuentaRetiro = CuentaOrigen = numeroCuenta.Trim();
        Canal.Operativo.UltimaCuentaAhorroId = cuentaId;
        Canal.Operativo.UltimoNumeroCuenta = numeroCuenta.Trim();
        if (IndicePestana == 0 && PuedeDepositar)
        {
            ConsultarCuentaDepositoCommand.Execute(null);
        }
        else if (IndicePestana == 1 && PuedeRetirar)
        {
            ConsultarCuentaRetiroCommand.Execute(null);
        }
        else if (IndicePestana == 2 && PuedeTransferir)
        {
            ConsultarOrigenTransferenciaCommand.Execute(null);
        }
    }

    /// <inheritdoc />
    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        EstablecerAutorizacion(
            sesion.TieneCapacidad(CatalogoPermisos.DepositarAhorro),
            sesion.TieneCapacidad(CatalogoPermisos.RetirarAhorro),
            sesion.TieneCapacidad(CatalogoPermisos.TransferirEntreCuentas));
    }

    internal void EstablecerAutorizacion(bool puedeDepositar, bool puedeRetirar, bool puedeTransferir)
    {
        CancelarConfirmacion();
        PuedeDepositar = puedeDepositar;
        PuedeRetirar = puedeRetirar;
        PuedeTransferir = puedeTransferir;
        IndicePestana = puedeDepositar ? 0 : puedeRetirar ? 1 : 2;
    }

    [RelayCommand]
    private void FijarMontoDeposito(string? monto)
    {
        if (!string.IsNullOrWhiteSpace(monto))
        {
            MontoDepositoTexto = monto;
        }
    }

    [RelayCommand]
    private void FijarMontoRetiro(string? monto)
    {
        if (!string.IsNullOrWhiteSpace(monto))
        {
            MontoRetiroTexto = monto;
        }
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
            PublicarAviso(TipoNotificacion.Error, "Ingrese el número o identificador de la cuenta para consultar.");
            return Task.CompletedTask;
        }

        CuentaDeposito = entrada;
        InvalidarCuentaDeposito();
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
                if (!CoincideCuentaConsultada(CuentaDeposito, entrada, r.CuentaAhorroId, r.NumeroCuenta))
                {
                    return;
                }

                _cuentaDepositoConfirmada = r.CuentaAhorroId;
                Canal.Operativo.UltimaCuentaAhorroId = r.CuentaAhorroId;
                Canal.Operativo.UltimoNumeroCuenta = r.NumeroCuenta;
                ResumenCuentaDeposito = $"{r.NombreTitular} ({r.IdentificacionTitular}) · Cuenta {r.NumeroCuenta} ({EtiquetaEstadoCuenta(r.EstadoCuenta)}) · "
                    + $"Disponible {FormatosOperativos.FormatearDolares(r.SaldoDisponible?.Centavos ?? 0)}";
            },
            InvalidarCuentaDeposito,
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

        if (_cuentaDepositoConfirmada is not { } cuentaId)
        {
            PublicarAviso(TipoNotificacion.Error, "Consulte la cuenta antes de registrar la operación.");
            return Task.CompletedTask;
        }
        var turnoTexto = string.IsNullOrWhiteSpace(TurnoDepositoId) ? Canal.Operativo.TurnoActivoId : TurnoDepositoId;
        if (!FormatosOperativos.TryParseCentavos(MontoDepositoTexto, out var montoCentavos)
            || !FormatosOperativos.TryParseUuidOpcional(turnoTexto, out var turnoId))
        {
            PublicarAviso(TipoNotificacion.Error, "Indique cuenta, monto positivo y un identificador válido de turno (si aplica).");
            return Task.CompletedTask;
        }

        var solicitud = new DepositarAhorroSolicitud
        {
            Monto = new Dinero { Centavos = montoCentavos },
            TurnoId = turnoId,
            Naturaleza = "C",
            DocumentoSoporte = DocumentoDeposito.Trim(),
        };
        solicitud.CuentaAhorroId = cuentaId;

        if (!string.IsNullOrWhiteSpace(BeneficiarioDeposito) || !string.IsNullOrWhiteSpace(OrigenFondosDeposito)
            || !string.IsNullOrWhiteSpace(DestinoFondosDeposito))
        {
            solicitud.FormularioLicitud = new FormularioLicitudDepositoContrato
            {
                BeneficiarioFinal = BeneficiarioDeposito.Trim(),
                OrigenFondos = OrigenFondosDeposito.Trim(),
                DestinoFondos = DestinoFondosDeposito.Trim(),
                Forma = "EFECTIVO",
            };
        }

        PrepararConfirmacion("Confirmar depósito", ResumenCuentaDeposito, montoCentavos,
            token => EnviarDepositoAsync(solicitud, token), () => PuedeDepositar);
        return Task.CompletedTask;
    }

    private Task EnviarDepositoAsync(DepositarAhorroSolicitud solicitud, CancellationToken ct) =>
        EjecutarEscrituraAsync(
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

    [RelayCommand]
    private Task ConsultarCuentaRetiroAsync(CancellationToken ct)
    {
        var entrada = ResolverCuenta(CuentaRetiro);
        if (entrada.Length == 0)
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese el número o identificador de la cuenta para consultar disponibilidad de retiro.");
            return Task.CompletedTask;
        }

        CuentaRetiro = entrada;
        InvalidarCuentaRetiro();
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
                if (!CoincideCuentaConsultada(CuentaRetiro, entrada, r.CuentaAhorroId, r.NumeroCuenta))
                {
                    return;
                }

                _cuentaRetiroConfirmada = r.CuentaAhorroId;
                Canal.Operativo.UltimaCuentaAhorroId = r.CuentaAhorroId;
                Canal.Operativo.UltimoNumeroCuenta = r.NumeroCuenta;
                ResumenCuentaRetiro = FormatearResumenDisponibilidad(r);
            },
            InvalidarCuentaRetiro,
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

        if (_cuentaRetiroConfirmada is not { } cuentaId)
        {
            PublicarAviso(TipoNotificacion.Error, "Consulte la cuenta antes de registrar la operación.");
            return Task.CompletedTask;
        }
        var turnoTexto = string.IsNullOrWhiteSpace(TurnoRetiroId) ? Canal.Operativo.TurnoActivoId : TurnoRetiroId;
        if (!FormatosOperativos.TryParseCentavos(MontoRetiroTexto, out var montoCentavos)
            || !FormatosOperativos.TryParseUuidOpcional(turnoTexto, out var turnoId)
            || !FormatosOperativos.TryParseUuidOpcional(SolicitudAprobacionRetiroId, out var solAprobId)
            || !FormatosOperativos.TryParseUuidOpcional(AprobadoPorRetiro, out var aprobadoPor)
            || !FormatosOperativos.TryParseUuidOpcional(ArchivoLicitudRetiroId, out var archivoLicitudId))
        {
            PublicarAviso(TipoNotificacion.Error, "Verifique la cuenta, el monto positivo de retiro y los identificadores opcionales.");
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
        solicitud.CuentaAhorroId = cuentaId;

        if (!string.IsNullOrWhiteSpace(BeneficiarioRetiro) || !string.IsNullOrWhiteSpace(OrigenFondosRetiro)
            || !string.IsNullOrWhiteSpace(DestinoFondosRetiro) || archivoLicitudId.Length > 0)
        {
            solicitud.FormularioLicitud = new FormularioLicitudDepositoContrato
            {
                BeneficiarioFinal = BeneficiarioRetiro.Trim(),
                OrigenFondos = OrigenFondosRetiro.Trim(),
                DestinoFondos = DestinoFondosRetiro.Trim(),
                Forma = "EFECTIVO",
                ArchivoId = archivoLicitudId,
            };
        }

        PrepararConfirmacion("Confirmar retiro", ResumenCuentaRetiro, montoCentavos,
            token => EnviarRetiroAsync(solicitud, token), () => PuedeRetirar);
        return Task.CompletedTask;
    }

    private Task EnviarRetiroAsync(RetirarAhorroSolicitud solicitud, CancellationToken ct) =>
        EjecutarEscrituraAsync(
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
                    ResumenResultadoRetiro = "Pendiente de doble firma · Solicitud vinculada.";
                    PublicarAviso(TipoNotificacion.Advertencia, $"Retiro pendiente de autorización (solicitud {r.SolicitudAprobacionId}).");
                    return;
                }

                ResumenResultadoRetiro = $"Comp. {r.Comprobante} · Asiento {r.NumeroAsiento} · Saldo resultante {FormatosOperativos.FormatearDolares(r.SaldoResultante?.Centavos ?? 0)}";
                PublicarAviso(TipoNotificacion.Exito, $"Retiro confirmado · Comprobante {r.Comprobante}.");
            },
            ct);

    [RelayCommand]
    private Task ConsultarOrigenTransferenciaAsync(CancellationToken ct) =>
        ConsultarTransferenciaInternoAsync(() => CuentaOrigen, r =>
        {
            _cuentaOrigenConfirmada = r.CuentaAhorroId;
            ResumenCuentaOrigen = FormatearResumenDisponibilidad(r);
        }, InvalidarCuentaOrigen, ct);

    [RelayCommand]
    private Task ConsultarDestinoTransferenciaAsync(CancellationToken ct) =>
        ConsultarTransferenciaInternoAsync(() => CuentaDestino, r =>
        {
            _cuentaDestinoConfirmada = r.CuentaAhorroId;
            ResumenCuentaDestino = FormatearResumenDisponibilidad(r);
        }, InvalidarCuentaDestino, ct);

    private Task ConsultarTransferenciaInternoAsync(
        Func<string> leerCuenta,
        Action<ConsultarCuentaRetiroRespuesta> alEncontrar,
        Action limpiar,
        CancellationToken ct)
    {
        var entrada = leerCuenta().Trim();
        limpiar();
        if (entrada.Length == 0)
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese el número o identificador de la cuenta.");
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
            r =>
            {
                if (CoincideCuentaConsultada(leerCuenta(), entrada, r.CuentaAhorroId, r.NumeroCuenta))
                {
                    alEncontrar(r);
                }
            },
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

        if (_cuentaOrigenConfirmada is not { } origen || _cuentaDestinoConfirmada is not { } destino)
        {
            PublicarAviso(TipoNotificacion.Error, "Consulte las cuentas de origen y destino antes de transferir.");
            return Task.CompletedTask;
        }

        if (!FormatosOperativos.TryParseCentavos(MontoTransferenciaTexto, out var montoCentavos)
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
        solicitud.CuentaOrigenId = origen;
        solicitud.CuentaDestinoId = destino;

        PrepararConfirmacion("Confirmar transferencia", $"Origen: {ResumenCuentaOrigen}\nDestino: {ResumenCuentaDestino}", montoCentavos,
            token => EnviarTransferenciaAsync(solicitud, token), () => PuedeTransferir);
        return Task.CompletedTask;
    }

    private Task EnviarTransferenciaAsync(TransferirEntreCuentasSolicitud solicitud, CancellationToken ct) =>
        EjecutarEscrituraAsync(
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
                    ResumenResultadoTransferencia = "Pendiente de doble firma · Solicitud vinculada.";
                    PublicarAviso(TipoNotificacion.Advertencia, $"Transferencia pendiente de doble firma (solicitud {r.SolicitudAprobacionId}).");
                    return;
                }

                ResumenResultadoTransferencia = $"Comp. {r.Comprobante} · Asiento {r.NumeroAsiento} · "
                    + $"Origen {FormatosOperativos.FormatearDolares(r.SaldoOrigenResultante?.Centavos ?? 0)} · "
                    + $"Destino {FormatosOperativos.FormatearDolares(r.SaldoDestinoResultante?.Centavos ?? 0)}";
                PublicarAviso(TipoNotificacion.Exito, $"Transferencia confirmada · Comprobante {r.Comprobante}.");
            },
            ct);

    private string ResolverCuenta(string entrada) =>
        string.IsNullOrWhiteSpace(entrada)
            ? Canal.Operativo.UltimoNumeroCuenta ?? Canal.Operativo.UltimaCuentaAhorroId ?? string.Empty
            : entrada.Trim();

    private bool CoincideCuentaConsultada(string campoActual, string entrada, string id, string numero)
    {
        if (!string.Equals(campoActual.Trim(), entrada, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var coincide = FormatosOperativos.TryParseUuid(id, out var idRespuesta)
            && (FormatosOperativos.TryParseUuid(entrada, out var idSolicitado)
                ? idRespuesta == idSolicitado
                : string.Equals(entrada, numero, StringComparison.OrdinalIgnoreCase));
        if (!coincide)
        {
            PublicarAviso(TipoNotificacion.Error, "El servidor no confirmó la identidad de la cuenta consultada.");
        }

        return coincide;
    }

    private static string EtiquetaEstadoCuenta(string estado) => estado switch
    {
        "ACTIVA" => "Activa",
        "INACTIVA" => "Inactiva",
        "BLOQUEADA" => "Bloqueada",
        "CANCELADA" => "Cancelada",
        _ => "Sin estado disponible",
    };

    private static string FormatearResumenDisponibilidad(ConsultarCuentaRetiroRespuesta r) =>
        $"{r.NombreTitular} · {r.NumeroCuenta} ({EtiquetaEstadoCuenta(r.EstadoCuenta)}) · Contable {FormatosOperativos.FormatearDolares(r.SaldoContable?.Centavos ?? 0)} · "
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
            SolicitudAprobacionRetiroId = AprobadoPorRetiro = ResumenResultadoRetiro =
            BeneficiarioRetiro = OrigenFondosRetiro = DestinoFondosRetiro = ArchivoLicitudRetiroId = string.Empty;
        CuentaOrigen = ResumenCuentaOrigen = CuentaDestino = ResumenCuentaDestino = MontoTransferenciaTexto =
            DocumentoTransferencia = SolicitudAprobacionTransferenciaId = AprobadoPorTransferencia =
            ResumenResultadoTransferencia = string.Empty;
        SupervisoresDisponibles.Clear();
        SupervisoresDisponibles.Add(new OpcionUsuarioCatalogo(string.Empty, "Sin supervisor asignado"));
        SupervisorRetiroSeleccionado = SupervisoresDisponibles[0];
        SupervisorTransferenciaSeleccionado = SupervisoresDisponibles[0];
    }
}
