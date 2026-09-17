using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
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
public sealed partial class AhorroOperacionViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private NavigationStore? _navigationStore;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _ocupado;

    public bool IsBusy => Ocupado;

    [ObservableProperty]
    private string _busyMessage = "Procesando operación...";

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

    public AhorroOperacionViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
    }

    public AhorroOperacionViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<SesionActual>()! : null!) { }

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        _navigationStore = navigationStore;
    }

    partial void OnEsDepositoChanged(bool value) => OnPropertyChanged(nameof(Titulo));

    partial void OnMedioPagoIdChanged(Guid value) => OnPropertyChanged(nameof(RequiereBancoYReferencia));

    partial void OnTurnoActivoChanged(TurnoCajaDto? value) => OnPropertyChanged(nameof(TurnoTexto));

    public void Inicializar(AhorroOperacionParams parametros)
    {
        EsDeposito = parametros.EsDeposito;
        BusyMessage = EsDeposito ? "Procesando depósito..." : "Procesando retiro...";
        _ = CargarAsync(parametros.NumeroCuenta, CancellationToken.None);
    }

    [RelayCommand]
    private async Task ConfirmarAsync(CancellationToken ct)
    {
        if (Cuenta is null)
        {
            _navigationStore?.ShowError("Sin libreta cargada para operar.");
            return;
        }

        if (Cuenta.Estado != "Activa")
        {
            _navigationStore?.ShowError($"La libreta {Cuenta.NumeroCuenta} se encuentra '{Cuenta.Estado}'. No admite movimientos.");
            return;
        }

        if (MontoOperacion is null or <= 0)
        {
            _navigationStore?.ShowError("El monto de la transacción debe ser mayor a $ 0.00.");
            return;
        }

        var medio = MediosPago.FirstOrDefault(m => m.Id == MedioPagoId);
        if (medio is null)
        {
            _navigationStore?.ShowError("Seleccione la forma de pago.");
            return;
        }

        if (medio.EsEfectivo && TurnoActivo is null)
        {
            _navigationStore?.ShowError("Regla de Ventanilla: todo movimiento de efectivo exige turno de caja abierto.");
            return;
        }

        if (!medio.EsEfectivo && string.IsNullOrWhiteSpace(Referencia))
        {
            _navigationStore?.ShowError("Para pagos no en efectivo ingrese el número de referencia o comprobante.");
            return;
        }

        if (!EsDeposito && Cuenta.Saldo < MontoOperacion)
        {
            _navigationStore?.ShowError($"Saldo insuficiente. Disponible: $ {Cuenta.Saldo:N2}.");
            return;
        }

        var numero = Cuenta.NumeroCuenta;
        var monto = MontoOperacion.Value;
        _navigationStore?.ShowConfirmation(
            title: Titulo,
            message: $"¿Confirma {(EsDeposito ? "el depósito" : "el retiro")} por $ {monto:N2}?",
            confirmText: EsDeposito ? "Confirmar depósito" : "Confirmar retiro",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarAsync(numero, monto, medio, token)),
            isDanger: !EsDeposito,
            details:
            [
                ("Libreta:", numero),
                ("Monto:", $"$ {monto:N2}"),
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
            _navigationStore?.SolicitarNavegacion("Ahorros");
            return;
        }

        _navigationStore?.SolicitarNavegacion("Ahorros", Cuenta.NumeroCuenta);
    }

    private async Task CargarAsync(string numeroCuenta, CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new ObtenerCuentaAhorro(numeroCuenta), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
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

            var t = await _mediador.Send(new ListarTurnos(SoloAbiertos: true), ct);
            if (t.EsExitoso)
            {
                TurnoActivo = t.Valor.FirstOrDefault(x => x.Estado == "Abierto");
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    private async Task EjecutarAsync(string numeroCuenta, decimal monto, MedioPagoDto medio, CancellationToken ct)
    {
        _navigationStore?.CloseModal();

        try
        {
            Ocupado = true;
            var usuarioId = _sesion?.UsuarioId ?? "admin";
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
                    _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                    return;
                }

                _navigationStore?.ShowSuccess($"Depósito de $ {monto:N2} acreditado correctamente.");
            }
            else
            {
                var r = await _mediador.Send(new RetirarAhorro(
                    cuentaId, monto, medio.Id, usuarioId, turnoId,
                    string.IsNullOrWhiteSpace(Referencia) ? null : Referencia.Trim(),
                    string.IsNullOrWhiteSpace(Banco) ? null : Banco.Trim()), ct);
                if (!r.EsExitoso)
                {
                    _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                    return;
                }

                _navigationStore?.ShowSuccess($"Retiro de $ {monto:N2} debitado correctamente.");
            }

            _navigationStore?.SolicitarNavegacion("Ahorros", numeroCuenta);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }
}
