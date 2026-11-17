using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;

namespace SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;

/// <summary>
/// Depósito / retiro en ventanilla (equivale a las acciones de
/// savings-account de Mifos). Respeta la Regla de Ventanilla.
/// </summary>
public sealed partial class AhorroOperacionViewModel : MediosPagoBase
{
    private long _revisionCarga;
    private Func<bool> CapturarContexto()
    {
        var vida = TokenVida;
        var version = _sesion.Version;
        var revision = _revisionCarga;
        var entidad = Cuenta?.Id;
        return () => !vida.IsCancellationRequested && version == _sesion.Version && revision == _revisionCarga && entidad == Cuenta?.Id;
    }

    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
    {
        var contexto = CapturarContexto();
        var modal = _navigationStore.CurrentModalViewModel;
        return SolicitudVigente.EnviarAsync(_mediador, solicitud, _sesion,
            () => contexto() && ReferenceEquals(modal, _navigationStore.CurrentModalViewModel), TokenVida, ct);
    }

    private IAsyncRelayCommand CrearConfirmacionVigente(Func<CancellationToken, Task> ejecutar)
    {
        var contexto = CapturarContexto();
        return ConfirmacionVigente.Crear(_sesion, ejecutar, () => contexto() && !IsBusy, TokenVida);
    }

    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;
    private readonly IDialogService _dialogos;
    private readonly SICAFIN.Application.Common.IFechaOperativa _fecha;
    [ObservableProperty] private string? _errorConsulta;
    public bool HayErrorConsulta => !string.IsNullOrWhiteSpace(ErrorConsulta);
    partial void OnErrorConsultaChanged(string? value) { OnPropertyChanged(nameof(HayErrorConsulta)); ConfirmarCommand.NotifyCanExecuteChanged(); }

    [ObservableProperty]
    private bool _esDeposito = true;

    [ObservableProperty]
    private string _numeroCuentaBusqueda = string.Empty;

    [ObservableProperty]
    private CuentaAhorroDto? _cuenta;

    [ObservableProperty]
    private decimal? _montoOperacion;

    [ObservableProperty]
    private MovimientoAhorroDto? _ultimoMovimiento;

    public DateTime? FechaRegistroLocal => UltimoMovimiento is { } movimiento
        ? DateTime.SpecifyKind(movimiento.Fecha, DateTimeKind.Utc).ToLocalTime() : null;

    partial void OnUltimoMovimientoChanged(MovimientoAhorroDto? value) => OnPropertyChanged(nameof(FechaRegistroLocal));

    [ObservableProperty]
    private decimal _saldoAnterior;

    [ObservableProperty]
    private Guid _idUltimoMovimiento;

    [ObservableProperty]
    private bool _mostrarRecibo;

    [ObservableProperty]
    private bool _datosReciboDisponibles;

    public bool MostrarCabeceraCuenta => TieneCuenta && (!MostrarRecibo || DatosReciboDisponibles);
    public bool TieneCuenta => Cuenta is not null;
    public bool MostrarFormulario => TieneCuenta && !MostrarRecibo;

    partial void OnMostrarReciboChanged(bool value)
    {
        OnPropertyChanged(nameof(MostrarFormulario));
        OnPropertyChanged(nameof(MostrarCabeceraCuenta));
    }

    partial void OnDatosReciboDisponiblesChanged(bool value) => OnPropertyChanged(nameof(MostrarCabeceraCuenta));
    partial void OnIdUltimoMovimientoChanged(Guid value) => OnPropertyChanged(nameof(CodigoRecibo));

    public string Titulo => EsDeposito ? "Depositar" : "Retirar";
    public string EtiquetaImporte => EsDeposito ? "Importe a depositar" : "Importe a retirar";
    public string AccionRevision => EsDeposito ? "Revisar depósito" : "Revisar retiro";
    public string TituloRecibo => EsDeposito ? "Depósito registrado" : "Retiro registrado";

    /// <summary>Efectivo elegido sin turno abierto: se avisa antes de operar.</summary>
    public bool NecesitaTurno =>
        MediosPago.FirstOrDefault(m => m.Id == MedioPagoId)?.EsEfectivo == true && TurnoActivo is null;

    public string CajeroActual => _sesion.UsuarioId;

    public string CodigoRecibo => IdUltimoMovimiento == Guid.Empty
        ? string.Empty
        : $"N° {IdUltimoMovimiento.ToString()[..8].ToUpperInvariant()}";

    /// <summary>
    /// Saldo que quedaría en la cuenta tras la operación (vista previa).
    /// </summary>
    public decimal? SaldoResultante => (Cuenta?.Saldo, MontoOperacion) switch
    {
        (decimal saldo, decimal monto) => EsDeposito ? saldo + monto : saldo - monto,
        _ => null,
    };

    public bool SaldoInsuficiente =>
        !EsDeposito && Cuenta is not null && MontoOperacion is > 0 && MontoOperacion > Cuenta.SaldoDisponible;

    public string MedioPagoResumen => MedioPagoNombre ?? "Sin seleccionar";

    public AhorroOperacionViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore, IDialogService? dialogos = null,
        SICAFIN.Application.Common.IFechaOperativa? fecha = null)
    {
        BusyMessage = "Procesando operación...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        _dialogos = dialogos ?? new DialogService(mediador, navigationStore);
        _fecha = fecha ?? new SICAFIN.Application.Common.FechaOperativaSistema();
    }

    partial void OnEsDepositoChanged(bool value)
    {
        BusyMessage = value ? "Depositando..." : "Retirando...";
        OnPropertyChanged(nameof(Titulo));
        OnPropertyChanged(nameof(AccionRevision));
        OnPropertyChanged(nameof(EtiquetaImporte));
        OnPropertyChanged(nameof(TituloRecibo));
        OnPropertyChanged(nameof(SaldoResultante));
        OnPropertyChanged(nameof(SaldoInsuficiente));
        ConfirmarCommand.NotifyCanExecuteChanged();
    }

    partial void OnCuentaChanged(CuentaAhorroDto? value)
    {
        OnPropertyChanged(nameof(SaldoResultante));
        OnPropertyChanged(nameof(SaldoInsuficiente));
        OnPropertyChanged(nameof(TieneCuenta));
        OnPropertyChanged(nameof(MostrarCabeceraCuenta));
        OnPropertyChanged(nameof(MostrarFormulario));
        ConfirmarCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void ElegirDeposito() => EsDeposito = true;

    [RelayCommand]
    private void ElegirRetiro() => EsDeposito = false;

    /// <summary>Atajo de digitación: pone un monto redondo sugerido.</summary>
    [RelayCommand]
    private void PonerMonto(string? monto)
    {
        if (decimal.TryParse(monto, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var valor) && valor > 0)
        {
            MontoOperacion = valor;
        }
    }

    [RelayCommand]
    private void IrATurno() => _navigationStore.IrATurno();

    [RelayCommand]
    private void NuevaOperacion()
    {
        if (IsBusy) return;
        if (MostrarRecibo && !DatosReciboDisponibles) Cuenta = null;
        MostrarRecibo = false;
        DatosReciboDisponibles = false;
        UltimoMovimiento = null;
        IdUltimoMovimiento = Guid.Empty;
        MontoOperacion = null;
    }

    protected override void AlCambiarMedioPago()
    {
        OnPropertyChanged(nameof(NecesitaTurno));
        OnPropertyChanged(nameof(MedioPagoResumen));
        ConfirmarCommand.NotifyCanExecuteChanged();
    }

    partial void OnMontoOperacionChanged(decimal? value)
    {
        OnPropertyChanged(nameof(SaldoResultante));
        OnPropertyChanged(nameof(SaldoInsuficiente));
        RevalidarSiTieneError(nameof(MontoOperacion), ValidarMontoOperacion);
        ConfirmarCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeConfirmar() => Cuenta is not null && !HasErrors && !IsBusy && !MostrarRecibo && !HayErrorConsulta
        && _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.AhorrosOperar);

    private bool ValidarMontoOperacion()
    {
        return ValidarMontoPositivo(MontoOperacion, nameof(MontoOperacion), "monto de la transacción");
    }

    public void Inicializar(AhorroOperacionParams parametros)
    {
        EsDeposito = parametros.EsDeposito;
        BusyMessage = EsDeposito ? "Depositando..." : "Retirando...";
        NumeroCuentaBusqueda = parametros.NumeroCuenta;
        if (!string.IsNullOrWhiteSpace(parametros.NumeroCuenta))
            IniciarCarga(ct => CargarAsync(parametros.NumeroCuenta, ct), _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private void BuscarSocio()
    {
        var vigente = CapturarContexto();
        _dialogos.MostrarSelectorSocio(socio => { if (!vigente()) return; IniciarCarga(async ct =>
        {
            Cuenta = null;
            NuevaOperacion();
            NumeroCuentaBusqueda = string.Empty;
            var resultado = await EnviarAsync(new ListarCuentasAhorro(socio.Id), ct);
            if (ct.IsCancellationRequested) return;
            if (!resultado.EsExitoso) { _navigationStore.MostrarErrores(resultado.Errores); return; }
            var cuentas = resultado.Valor.Where(c => c.EstaActiva).ToArray();
            if (cuentas.Length == 0) { _navigationStore.MostrarError("El socio no tiene libretas de ahorro activas."); return; }
            var seleccionVigente = CapturarContexto();
            void Elegir(CuentaAhorroDto cuenta)
            {
                if (!seleccionVigente()) return;
                IniciarCarga(async token =>
            {
                Cuenta = null;
                NuevaOperacion();
                NumeroCuentaBusqueda = cuenta.NumeroCuenta;
                await CargarAsync(cuenta.NumeroCuenta, token);
            }, _navigationStore.MostrarErrorInesperado);
            }
            if (cuentas.Length == 1)
            {
                NumeroCuentaBusqueda = cuentas[0].NumeroCuenta;
                await CargarAsync(cuentas[0].NumeroCuenta, ct);
            }
            else _dialogos.MostrarSelectorLibreta(cuentas, EsDeposito, Elegir);
        }, _navigationStore.MostrarErrorInesperado); });
    }

    [RelayCommand]
    private async Task BuscarCuentaAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(NumeroCuentaBusqueda))
        {
            _navigationStore.MostrarError("Ingrese el número de cuenta para consultar.");
            return;
        }
        Cuenta = null;
        NuevaOperacion();
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenVida);
        await CargarAsync(NumeroCuentaBusqueda.Trim(), linked.Token);
    }

    [RelayCommand(CanExecute = nameof(PuedeConfirmar))]
    private async Task ConfirmarAsync(CancellationToken ct)
    {
        if (IsBusy || MostrarRecibo || HayErrorConsulta || !_sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.AhorrosOperar)) return;
        if (Cuenta is null)
        {
            _navigationStore.MostrarError("Sin cuenta cargada para operar.");
            return;
        }

        if (!Cuenta.EstaActiva)
        {
            _navigationStore.MostrarError($"La cuenta {Cuenta.NumeroCuenta} se encuentra '{Cuenta.Estado}'. No admite movimientos.");
            return;
        }
        if (EsDeposito ? Cuenta.BloqueoDeCreditos : Cuenta.BloqueoDeDebitos)
        {
            _navigationStore.MostrarError(EsDeposito ? "La cuenta tiene bloqueados los depósitos." : "La cuenta tiene bloqueados los retiros."); return;
        }
        if (!EsDeposito && (Cuenta.FechaVencimiento > _fecha.Hoy || Cuenta.BloqueadaHasta > _fecha.Hoy))
        {
            _navigationStore.MostrarError("La cuenta aún está bloqueada por plazo. No admite retiros en la fecha operativa."); return;
        }

        bool valido = ValidarMontoOperacion();
        valido &= ValidarMedioPago();
        valido &= ValidarReferencia();
        if (!valido)
        {
            ConfirmarCommand.NotifyCanExecuteChanged();
            return;
        }

        var medio = MediosPago.First(m => m.Id == MedioPagoId);
        if (medio.EsEfectivo && TurnoActivo is null)
        {
            _navigationStore.MostrarError($"El usuario '{_sesion.Codigo}' no tiene un turno abierto asignado. En Caja revise qué operador ocupa cada equipo. Un turno abierto para otro cajero no permite operar efectivo con esta sesión.");
            return;
        }

        if (!EsDeposito && Cuenta.SaldoDisponible < MontoOperacion)
        {
            _navigationStore.MostrarError($"Saldo insuficiente. Disponible: $ {Math.Max(Cuenta.SaldoDisponible, 0m):N2}.");
            return;
        }

        var numero = Cuenta.NumeroCuenta;
        var cuenta = Cuenta;
        var esDeposito = EsDeposito;
        var referencia = !medio.EsEfectivo && !string.IsNullOrWhiteSpace(Referencia) ? Referencia.Trim() : null;
        var banco = !medio.EsEfectivo && !string.IsNullOrWhiteSpace(Banco) ? Banco.Trim() : null;
        var turnoRevisado = medio.EsEfectivo ? TurnoActivo?.Id : null;
        bool registrada = false;
        var monto = MontoOperacion;
        if (monto is null)
        {
            return;
        }

        decimal montoValor = monto.Value;
        var resultante = EsDeposito ? Cuenta.Saldo + montoValor : Cuenta.Saldo - montoValor;
        _navigationStore.ShowConfirmation(
            title: Titulo,
            message: $"¿{(EsDeposito ? "Depositar" : "Retirar")} $ {montoValor:N2} {(EsDeposito ? "en" : "de")} la cuenta?",
            confirmText: EsDeposito ? "Sí, depositar" : "Sí, retirar",
            confirmCommand: CrearConfirmacionVigente(async token =>
            {
                if (registrada || IsBusy || MostrarRecibo || HayErrorConsulta || Cuenta?.Id != cuenta.Id
                    || !_sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.AhorrosOperar)) return;
                await EjecutarAsync(cuenta, esDeposito, montoValor, medio, referencia, banco, turnoRevisado, () => registrada = true, token);
            }),
            isDanger: !EsDeposito,
            details:
            [
                ("Cuenta:", numero),
                ("Monto:", $"$ {montoValor:N2}"),
                ("Saldo estimado antes de cargos:", $"$ {resultante:N2}"),
                ("Medio de pago:", medio.Nombre),
                ("Referencia:", referencia ?? "No aplica"),
                ("Banco:", banco ?? "No aplica"),
                ("Turno de caja:", turnoRevisado?.ToString() ?? "No aplica"),
            ]);
        await Task.CompletedTask;
    }

    [RelayCommand]
    private void Volver()
    {
        if (Cuenta is null)
        {
            _navigationStore.IrAAhorros();
            return;
        }

        _navigationStore.IrAAhorros(Cuenta.NumeroCuenta);
    }

    private async Task CargarAsync(string numeroCuenta, CancellationToken ct)
    {
        _revisionCarga++;
        ErrorConsulta = null;
        MediosPago.Clear(); MedioPagoId = Guid.Empty; TurnoActivo = null;
        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(new ObtenerCuentaAhorro(numeroCuenta), ct);
            ct.ThrowIfCancellationRequested();
            if (!r.EsExitoso)
            {
                ErrorConsulta = "No se pudo consultar la libreta. Intente nuevamente.";
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            Cuenta = r.Valor;

            await CargarMediosPagoAsync(token => EnviarAsync(new SICAFIN.Application.Catalogos.Consultas.ListarMediosPago(SoloActivos: true), token), ct);
            if (MediosPago.Count == 0) ErrorConsulta = "No hay medios de pago disponibles. Consulte nuevamente antes de operar.";

            await CargarTurnoAsync(token => EnviarAsync(new SICAFIN.Application.Caja.Consultas.ObtenerTurnoDelOperador(), token), ct);
            OnPropertyChanged(nameof(NecesitaTurno));
        }, ex => { ErrorConsulta = "No se pudo completar la consulta. Actualice antes de operar."; _navigationStore.MostrarErrorInesperado(ex); });
    }

    private async Task EjecutarAsync(CuentaAhorroDto cuenta, bool esDeposito, decimal monto, MedioPagoDto medio,
        string? referencia, string? banco, Guid? turnoRevisado, Action alRegistrar, CancellationToken ct)
    {
        _navigationStore.CloseModal();

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var cuentaId = cuenta.Id;
            var movimientosAnteriores = cuenta.Movimientos.Select(m => m.Id).ToHashSet();
            if (medio.EsEfectivo)
            {
                await CargarTurnoAsync(token => EnviarAsync(new SICAFIN.Application.Caja.Consultas.ObtenerTurnoDelOperador(), token), ct);
                if (TurnoActivo?.Id != turnoRevisado || TurnoActivo is not { Estado: "Abierto" })
                {
                    _navigationStore.MostrarError("El turno cambió o ya no está abierto. Consulte la cuenta y revise nuevamente la operación.");
                    return;
                }
            }
            var turnoId = medio.EsEfectivo ? turnoRevisado : null;

            IRequest<SICAFIN.Domain.Common.Resultado<Guid>> comando = esDeposito
                ? new DepositarAhorro(cuentaId, monto, medio.Id, usuarioId, turnoId, referencia, banco)
                : new RetirarAhorro(cuentaId, monto, medio.Id, usuarioId, turnoId, referencia, banco);
            var resultado = await EnviarAsync(comando, ct);
            if (!resultado.EsExitoso)
            {
                _navigationStore.MostrarErrores(resultado.Errores);
                return;
            }

            // La operación ya fue confirmada: nunca volver al formulario como si hubiera fallado.
            alRegistrar();
            EsDeposito = esDeposito;
            DatosReciboDisponibles = false;
            MostrarRecibo = true;
            try
            {
                var det = await EnviarAsync(new ObtenerCuentaAhorro(cuenta.NumeroCuenta), ct);
                if (det.EsExitoso)
                {
                    // Los comandos devuelven el id de la cuenta, no el id del movimiento.
                    // Solo mostramos un recibo detallado si hay una única coincidencia nueva.
                    var tipo = EsDeposito ? "Deposito" : "Retiro";
                    var candidatos = det.Valor.Movimientos.Where(m => !movimientosAnteriores.Contains(m.Id)
                        && m.Tipo == tipo && m.Monto == monto && m.MedioPagoId == medio.Id
                        && string.Equals(m.UsuarioId, usuarioId, StringComparison.OrdinalIgnoreCase)).ToArray();
                    if (candidatos.Length == 1)
                    {
                        Cuenta = det.Valor;
                        UltimoMovimiento = candidatos[0];
                        SaldoAnterior = candidatos[0].SaldoPosterior + (EsDeposito ? -monto : monto);
                        IdUltimoMovimiento = candidatos[0].Id;
                        DatosReciboDisponibles = true;
                        return;
                    }
                }
            }
            catch (OperationCanceledException) { return; }
            catch (Exception ex)
            {
                _navigationStore.RegistrarErrorInesperado(ex, "Consulta del comprobante de ahorro");
            }

            _navigationStore.MostrarAdvertencia("La operación se registró, pero no se pudo consultar el comprobante. Consulte la libreta antes de volver a operar.");
        }, _navigationStore.MostrarErrorInesperado);
    }

    protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is nameof(IsBusy) or nameof(MostrarRecibo)) ConfirmarCommand.NotifyCanExecuteChanged();
    }
}
