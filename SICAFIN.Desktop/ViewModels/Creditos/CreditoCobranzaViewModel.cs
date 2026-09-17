using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Creditos;

/// <summary>
/// Cobro de cuotas en ventanilla y reversión del último pago.
/// </summary>
public sealed partial class CreditoCobranzaViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private NavigationStore? _navigationStore;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _ocupado;

    public bool IsBusy => Ocupado;

    [ObservableProperty]
    private string _busyMessage = "Procesando cobro...";

    [ObservableProperty]
    private CreditoDto? _credito;

    [ObservableProperty]
    private decimal? _montoCobro;

    [ObservableProperty]
    private Guid _medioPagoId;

    [ObservableProperty]
    private string? _referencia;

    [ObservableProperty]
    private string? _banco;

    [ObservableProperty]
    private bool _permitirExcedente;

    [ObservableProperty]
    private string _motivoReversion = string.Empty;

    [ObservableProperty]
    private TurnoCajaDto? _turnoActivo;

    public ObservableCollection<MedioPagoDto> MediosPago { get; } = [];

    public bool RequiereBancoYReferencia =>
        MediosPago.FirstOrDefault(m => m.Id == MedioPagoId) is { EsEfectivo: false };

    public string TurnoTexto => TurnoActivo is null
        ? "Sin turno abierto (solo medios no efectivos)"
        : "Turno de caja abierto";

    public string ProximaCuotaTexto => Credito?.Cuotas.FirstOrDefault(c => c.Estado == "Pendiente") is { } cuota
        ? $"Cuota {cuota.Numero} · vence {cuota.Vencimiento:dd/MM/yyyy} · $ {cuota.Total:N2}"
        : "Sin cuotas pendientes";

    public CreditoCobranzaViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
    }

    public CreditoCobranzaViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<SesionActual>()! : null!) { }

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        _navigationStore = navigationStore;
    }

    partial void OnCreditoChanged(CreditoDto? value) => OnPropertyChanged(nameof(ProximaCuotaTexto));

    partial void OnMedioPagoIdChanged(Guid value) => OnPropertyChanged(nameof(RequiereBancoYReferencia));

    partial void OnTurnoActivoChanged(TurnoCajaDto? value) => OnPropertyChanged(nameof(TurnoTexto));

    public void Inicializar(CreditoParams parametros)
    {
        _ = CargarAsync(parametros.CreditoId, CancellationToken.None);
    }

    [RelayCommand]
    private async Task ConfirmarCobroAsync(CancellationToken ct)
    {
        if (Credito is null)
        {
            _navigationStore?.ShowError("Consulte un crédito activo primero.");
            return;
        }

        if (Credito.Estado != "Activo")
        {
            _navigationStore?.ShowError($"La operación se encuentra en estado '{Credito.Estado}'. Solo se cobran cuotas a créditos activos.");
            return;
        }

        if (MontoCobro is null or <= 0)
        {
            _navigationStore?.ShowError("El monto a pagar debe ser mayor a $ 0.00.");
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
            _navigationStore?.ShowError("Regla de Caja: El pago en efectivo exige un turno de caja abierto.");
            return;
        }

        if (!medio.EsEfectivo && string.IsNullOrWhiteSpace(Referencia))
        {
            _navigationStore?.ShowError("Para pagos no en efectivo debe ingresar el número de referencia / comprobante.");
            return;
        }

        var creditoId = Credito.Id;
        var numero = Credito.NumeroCredito;
        var monto = MontoCobro.Value;
        _navigationStore?.ShowConfirmation(
            title: "Confirmar Cobro de Cuota",
            message: $"¿Desea asentar el cobro de $ {monto:N2} para la operación {numero}?",
            confirmText: "Cobrar Cuota",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarCobroAsync(creditoId, numero, monto, medio, token)),
            isDanger: false,
            details:
            [
                ("Operación:", numero),
                ("Monto:", $"$ {monto:N2}"),
                ("Forma de Pago:", medio.Nombre),
                ("Turno de Caja:", TurnoActivo != null ? "Abierto" : "N/A"),
            ]);
        await Task.CompletedTask;
    }

    [RelayCommand]
    private async Task ReversarAsync(CancellationToken ct)
    {
        if (Credito is null)
        {
            _navigationStore?.ShowError("Consulte un crédito primero.");
            return;
        }

        if (TurnoActivo is null)
        {
            _navigationStore?.ShowError("Se requiere un turno de caja abierto para registrar la reversión del pago.");
            return;
        }

        if (string.IsNullOrWhiteSpace(MotivoReversion))
        {
            _navigationStore?.ShowError("Debe especificar el motivo formal de la reversión.");
            return;
        }

        var creditoId = Credito.Id;
        var numero = Credito.NumeroCredito;
        var motivo = MotivoReversion.Trim();
        _navigationStore?.ShowConfirmation(
            title: "Reversión de Pago de Crédito",
            message: $"¿Confirma la anulación del último pago realizado en el crédito {numero}? Se reabrirán las cuotas y se creará el asiento espejo.",
            confirmText: "Reversar Pago",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarReversionAsync(creditoId, numero, motivo, token)),
            isDanger: true,
            details:
            [
                ("Operación:", numero),
                ("Motivo:", motivo),
            ]);
        await Task.CompletedTask;
    }

    [RelayCommand]
    private void Volver()
    {
        if (Credito is null)
        {
            _navigationStore?.SolicitarNavegacion("Prestamos");
            return;
        }

        _navigationStore?.SolicitarNavegacion("Prestamos", new CreditoParams(Credito.Id));
    }

    private async Task CargarAsync(Guid creditoId, CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new ObtenerCredito(creditoId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            Credito = r.Valor;
            MontoCobro = Credito.Cuotas.FirstOrDefault(c => c.Estado == "Pendiente")?.Total;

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

    private async Task EjecutarCobroAsync(Guid creditoId, string numero, decimal monto, MedioPagoDto medio, CancellationToken ct)
    {
        _navigationStore?.CloseModal();

        try
        {
            Ocupado = true;
            BusyMessage = "Procesando pago y asiento contable de cartera...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var turnoId = medio.EsEfectivo ? TurnoActivo?.Id : null;

            var r = await _mediador.Send(new PagarCuota(
                creditoId, monto, medio.Id, usuarioId, turnoId,
                string.IsNullOrWhiteSpace(Referencia) ? null : Referencia.Trim(),
                string.IsNullOrWhiteSpace(Banco) ? null : Banco.Trim(),
                PermitirExcedente), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Pago de $ {monto:N2} acreditado y contabilizado exitosamente.");
            _navigationStore?.SolicitarNavegacion("Prestamos", new CreditoParams(creditoId));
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

    private async Task EjecutarReversionAsync(Guid creditoId, string numero, string motivo, CancellationToken ct)
    {
        _navigationStore?.CloseModal();

        try
        {
            Ocupado = true;
            BusyMessage = "Reversando pago y reabriendo cuotas...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";

            var r = await _mediador.Send(new ReversarPagoCredito(creditoId, motivo, usuarioId, TurnoActivo!.Id), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess("¡Último pago reversado exitosamente! Las cuotas fueron restauradas.");
            _navigationStore?.SolicitarNavegacion("Prestamos", new CreditoParams(creditoId));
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
