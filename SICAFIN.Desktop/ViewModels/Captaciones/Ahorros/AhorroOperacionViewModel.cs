using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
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
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;

/// <summary>
/// Depósito / retiro en ventanilla (equivale a las acciones de
/// savings-account de Mifos). Respeta la Regla de Ventanilla.
/// </summary>
public sealed partial class AhorroOperacionViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;

    [ObservableProperty]
    private bool _esDeposito = true;

    [ObservableProperty]
    private CuentaAhorroDto? _cuenta;

    [ObservableProperty]
    private decimal? _montoOperacion;

    [ObservableProperty]
    private Guid _medioPagoId;

    [ObservableProperty]
    private string? _referencia;

    [ObservableProperty]
    private string? _banco;

    [ObservableProperty]
    private TurnoCajaDto? _turnoActivo;

    public ObservableCollection<MedioPagoDto> MediosPago { get; } = [];

    public string Titulo => EsDeposito ? "Depósito de ahorros" : "Retiro de ahorros";

    public bool RequiereBancoYReferencia =>
        MediosPago.FirstOrDefault(m => m.Id == MedioPagoId) is { EsEfectivo: false };

    public string TurnoTexto => TurnoActivo is null
        ? "Sin turno abierto (solo medios no efectivos)"
        : "Turno de caja abierto";

    public AhorroOperacionViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore)
    {
        BusyMessage = "Procesando operación...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
    }

    partial void OnEsDepositoChanged(bool value) => OnPropertyChanged(nameof(Titulo));

    partial void OnMedioPagoIdChanged(Guid value)
    {
        OnPropertyChanged(nameof(RequiereBancoYReferencia));
        RevalidarSiTieneError(nameof(MedioPagoId), ValidarMedioPago);
        RevalidarSiTieneError(nameof(Referencia), ValidarReferencia);
        ConfirmarCommand.NotifyCanExecuteChanged();
    }

    partial void OnMontoOperacionChanged(decimal? value)
    {
        RevalidarSiTieneError(nameof(MontoOperacion), ValidarMontoOperacion);
        ConfirmarCommand.NotifyCanExecuteChanged();
    }

    partial void OnReferenciaChanged(string? value)
    {
        RevalidarSiTieneError(nameof(Referencia), ValidarReferencia);
        ConfirmarCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeConfirmar() => !HasErrors;

    private bool ValidarMontoOperacion()
    {
        bool valido = MontoOperacion is > 0;
        AsignarError(nameof(MontoOperacion), valido ? null : "El monto de la transacción debe ser mayor a $ 0.00.");
        return valido;
    }

    private bool ValidarMedioPago()
    {
        bool valido = MediosPago.Any(m => m.Id == MedioPagoId);
        AsignarError(nameof(MedioPagoId), valido ? null : "Seleccione la forma de pago.");
        return valido;
    }

    private bool ValidarReferencia()
    {
        var medio = MediosPago.FirstOrDefault(m => m.Id == MedioPagoId);
        bool exige = medio is not null && !medio.EsEfectivo;
        bool valido = !exige || !string.IsNullOrWhiteSpace(Referencia);
        AsignarError(
            nameof(Referencia),
            valido ? null : "Para pagos no en efectivo ingrese el número de referencia o comprobante.");
        return valido;
    }

    partial void OnTurnoActivoChanged(TurnoCajaDto? value) => OnPropertyChanged(nameof(TurnoTexto));

    public void Inicializar(AhorroOperacionParams parametros)
    {
        EsDeposito = parametros.EsDeposito;
        BusyMessage = EsDeposito ? "Procesando depósito..." : "Procesando retiro...";
        IniciarCarga(ct => CargarAsync(parametros.NumeroCuenta, ct), _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand(CanExecute = nameof(PuedeConfirmar))]
    private async Task ConfirmarAsync(CancellationToken ct)
    {
        if (Cuenta is null)
        {
            _navigationStore.ShowError("Sin libreta cargada para operar.");
            return;
        }

        if (!Cuenta.EstaActiva)
        {
            _navigationStore.ShowError($"La libreta {Cuenta.NumeroCuenta} se encuentra '{Cuenta.Estado}'. No admite movimientos.");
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
            _navigationStore.ShowError("Regla de Ventanilla: todo movimiento de efectivo exige turno de caja abierto.");
            return;
        }

        if (!EsDeposito && Cuenta.Saldo < MontoOperacion)
        {
            _navigationStore.ShowError($"Saldo insuficiente. Disponible: $ {Cuenta.Saldo:N2}.");
            return;
        }

        var numero = Cuenta.NumeroCuenta;
        var monto = MontoOperacion;
        if (monto is null)
        {
            return;
        }

        decimal montoValor = monto.Value;
        _navigationStore.ShowConfirmation(
            title: Titulo,
            message: $"¿Confirma {(EsDeposito ? "el depósito" : "el retiro")} por $ {montoValor:N2}?",
            confirmText: EsDeposito ? "Confirmar depósito" : "Confirmar retiro",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarAsync(numero, montoValor, medio, token)),
            isDanger: !EsDeposito,
            details:
            [
                ("Libreta:", numero),
                ("Monto:", $"$ {montoValor:N2}"),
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
            _navigationStore.SolicitarNavegacion(Rutas.Ahorros);
            return;
        }

        _navigationStore.SolicitarNavegacion(Rutas.Ahorros, Cuenta.NumeroCuenta);
    }

    private async Task CargarAsync(string numeroCuenta, CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new ObtenerCuentaAhorro(numeroCuenta), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            Cuenta = r.Valor;

            var m = await _mediador.Send(new ListarMediosPago(SoloActivos: true), ct);
            if (m.EsExitoso)
            {
                MediosPago.Clear();
                foreach (var medio in m.Valor)
                {
                    MediosPago.Add(medio);
                }

                MedioPagoId = MediosPago.FirstOrDefault(x => x.EsEfectivo)?.Id
                    ?? MediosPago.FirstOrDefault()?.Id ?? Guid.Empty;
            }

            var t = await _mediador.Send(new ObtenerTurnoDelOperador(), ct);
            if (t.EsExitoso)
            {
                TurnoActivo = t.Valor;
            }
        }, _navigationStore.MostrarErrorInesperado);
    }

    private async Task EjecutarAsync(string numeroCuenta, decimal monto, MedioPagoDto medio, CancellationToken ct)
    {
        _navigationStore.CloseModal();

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var cuentaId = Cuenta!.Id;
            var turnoId = medio.EsEfectivo ? TurnoActivo?.Id : null;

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

                _navigationStore.ShowSuccess($"Depósito de $ {monto:N2} acreditado correctamente.");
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

                _navigationStore.ShowSuccess($"Retiro de $ {monto:N2} debitado correctamente.");
            }

            _navigationStore.SolicitarNavegacion(Rutas.Ahorros, numeroCuenta);
        }, _navigationStore.MostrarErrorInesperado);
    }
}
