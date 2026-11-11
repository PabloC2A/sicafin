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

namespace SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;

/// <summary>
/// Depósito / retiro en ventanilla (equivale a las acciones de
/// savings-account de Mifos). Respeta la Regla de Ventanilla.
/// </summary>
public sealed partial class AhorroOperacionViewModel : MediosPagoBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;
    private readonly IDialogService _dialogos;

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

    public AhorroOperacionViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore, IDialogService? dialogos = null)
    {
        BusyMessage = "Procesando operación...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        _dialogos = dialogos ?? new DialogService(mediador, navigationStore);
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

    private bool PuedeConfirmar() => Cuenta is not null && !HasErrors;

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
        _dialogos.MostrarSelectorSocio(socio => IniciarCarga(async ct =>
        {
            Cuenta = null;
            NuevaOperacion();
            NumeroCuentaBusqueda = string.Empty;
            var resultado = await _mediador.Send(new ListarCuentasAhorro(socio.Id), ct);
            if (ct.IsCancellationRequested) return;
            if (!resultado.EsExitoso) { _navigationStore.MostrarErrores(resultado.Errores); return; }
            var cuentas = resultado.Valor.Where(c => c.EstaActiva).ToArray();
            if (cuentas.Length == 0) { _navigationStore.MostrarError("El socio no tiene libretas de ahorro activas."); return; }
            void Elegir(CuentaAhorroDto cuenta) => IniciarCarga(async token =>
            {
                Cuenta = null;
                NuevaOperacion();
                NumeroCuentaBusqueda = cuenta.NumeroCuenta;
                await CargarAsync(cuenta.NumeroCuenta, token);
            }, _navigationStore.MostrarErrorInesperado);
            if (cuentas.Length == 1)
            {
                NumeroCuentaBusqueda = cuentas[0].NumeroCuenta;
                await CargarAsync(cuentas[0].NumeroCuenta, ct);
            }
            else _dialogos.MostrarSelectorLibreta(cuentas, EsDeposito, Elegir);
        }, _navigationStore.MostrarErrorInesperado));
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
            _navigationStore.MostrarError("Regla de Ventanilla: todo movimiento de efectivo exige turno de caja abierto.");
            return;
        }

        if (!EsDeposito && Cuenta.SaldoDisponible < MontoOperacion)
        {
            _navigationStore.MostrarError($"Saldo insuficiente. Disponible: $ {Math.Max(Cuenta.SaldoDisponible, 0m):N2}.");
            return;
        }

        var numero = Cuenta.NumeroCuenta;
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
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarAsync(numero, montoValor, medio, token)),
            isDanger: !EsDeposito,
            details:
            [
                ("Cuenta:", numero),
                ("Monto:", $"$ {montoValor:N2}"),
                ("Saldo resultante:", $"$ {resultante:N2}"),
                ("Medio de pago:", medio.Nombre),
                ("Turno de caja:", TurnoActivo != null ? "Abierto" : "N/A"),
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
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new ObtenerCuentaAhorro(numeroCuenta), ct);
            ct.ThrowIfCancellationRequested();
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            Cuenta = r.Valor;

            await CargarMediosPagoAsync(_mediador, ct);

            await CargarTurnoAsync(_mediador, ct);
            OnPropertyChanged(nameof(NecesitaTurno));
        }, _navigationStore.MostrarErrorInesperado);
    }

    private async Task EjecutarAsync(string numeroCuenta, decimal monto, MedioPagoDto medio, CancellationToken ct)
    {
        _navigationStore.CloseModal();

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var cuentaId = Cuenta!.Id;
            var movimientosAnteriores = Cuenta.Movimientos.Select(m => m.Id).ToHashSet();
            var turnoId = TurnoIdParaEfectivo(medio.EsEfectivo);

            if (EsDeposito)
            {
                var r = await _mediador.Send(new DepositarAhorro(
                    cuentaId, monto, medio.Id, usuarioId, turnoId,
                    string.IsNullOrWhiteSpace(Referencia) ? null : Referencia.Trim(),
                    string.IsNullOrWhiteSpace(Banco) ? null : Banco.Trim()), ct);
                if (!r.EsExitoso)
                {
                    _navigationStore.MostrarErrores(r.Errores);
                    return;
                }

            }
            else
            {
                var r = await _mediador.Send(new RetirarAhorro(
                    cuentaId, monto, medio.Id, usuarioId, turnoId,
                    string.IsNullOrWhiteSpace(Referencia) ? null : Referencia.Trim(),
                    string.IsNullOrWhiteSpace(Banco) ? null : Banco.Trim()), ct);
                if (!r.EsExitoso)
                {
                    _navigationStore.MostrarErrores(r.Errores);
                    return;
                }

            }

            // La operación ya fue confirmada: nunca volver al formulario como si hubiera fallado.
            DatosReciboDisponibles = false;
            MostrarRecibo = true;
            try
            {
                var det = await _mediador.Send(new ObtenerCuentaAhorro(numeroCuenta), ct);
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
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
            catch (Exception ex)
            {
                _navigationStore.RegistrarErrorInesperado(ex, "Consulta del comprobante de ahorro");
            }

            _navigationStore.MostrarAdvertencia("La operación se registró, pero no se pudo consultar el comprobante. Consulte la libreta antes de volver a operar.");
        }, _navigationStore.MostrarErrorInesperado);
    }
}
