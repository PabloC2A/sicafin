using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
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
public sealed partial class CreditoCobranzaViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;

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

    public string ProximaCuotaTexto => Credito?.ProximaCuota is { } cuota
        ? $"Cuota {cuota.Numero} · vence {cuota.Vencimiento:dd/MM/yyyy} · $ {cuota.Total:N2}"
        : "Sin cuotas pendientes";

    public CreditoCobranzaViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore)
    {
        BusyMessage = "Procesando cobro...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
    }

    partial void OnCreditoChanged(CreditoDto? value) => OnPropertyChanged(nameof(ProximaCuotaTexto));

    partial void OnMedioPagoIdChanged(Guid value)
    {
        OnPropertyChanged(nameof(RequiereBancoYReferencia));
        RevalidarSiTieneError(nameof(MedioPagoId), ValidarMedioPago);
        RevalidarSiTieneError(nameof(Referencia), ValidarReferencia);
        ConfirmarCobroCommand.NotifyCanExecuteChanged();
    }

    partial void OnMontoCobroChanged(decimal? value)
    {
        RevalidarSiTieneError(nameof(MontoCobro), ValidarMontoCobro);
        ConfirmarCobroCommand.NotifyCanExecuteChanged();
    }

    partial void OnReferenciaChanged(string? value)
    {
        RevalidarSiTieneError(nameof(Referencia), ValidarReferencia);
        ConfirmarCobroCommand.NotifyCanExecuteChanged();
    }

    partial void OnMotivoReversionChanged(string value)
    {
        RevalidarSiTieneError(nameof(MotivoReversion), ValidarMotivoReversion);
        ReversarCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Solo errores de su sección: el motivo de reversión no bloquea el cobro.</summary>
    private bool PuedeCobrar() =>
        ObtenerError(nameof(MontoCobro)) is null
        && ObtenerError(nameof(MedioPagoId)) is null
        && ObtenerError(nameof(Referencia)) is null;

    /// <summary>Solo errores de su sección: un cobro inválido no bloquea la reversión.</summary>
    private bool PuedeReversar() => ObtenerError(nameof(MotivoReversion)) is null;

    private bool ValidarMontoCobro()
    {
        bool valido = MontoCobro is > 0;
        AsignarError(nameof(MontoCobro), valido ? null : "El monto a pagar debe ser mayor a $ 0.00.");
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
            valido ? null : "Para pagos no en efectivo debe ingresar el número de referencia / comprobante.");
        return valido;
    }

    private bool ValidarMotivoReversion()
    {
        bool valido = !string.IsNullOrWhiteSpace(MotivoReversion);
        AsignarError(nameof(MotivoReversion), valido ? null : "Debe especificar el motivo formal de la reversión.");
        return valido;
    }

    partial void OnTurnoActivoChanged(TurnoCajaDto? value) => OnPropertyChanged(nameof(TurnoTexto));

    public void Inicializar(CreditoParams parametros)
    {
        IniciarCarga(ct => CargarAsync(parametros.CreditoId, ct), _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand(CanExecute = nameof(PuedeCobrar))]
    private async Task ConfirmarCobroAsync(CancellationToken ct)
    {
        if (Credito is null)
        {
            _navigationStore.ShowError("Consulte un crédito activo primero.");
            return;
        }

        if (!Credito.PuedeCobrarse)
        {
            _navigationStore.ShowError($"La operación se encuentra en estado '{Credito.Estado}'. Solo se cobran cuotas a créditos activos.");
            return;
        }

        bool valido = ValidarMontoCobro();
        valido &= ValidarMedioPago();
        valido &= ValidarReferencia();
        if (!valido)
        {
            ConfirmarCobroCommand.NotifyCanExecuteChanged();
            return;
        }

        var medio = MediosPago.First(m => m.Id == MedioPagoId);
        if (medio.EsEfectivo && TurnoActivo is null)
        {
            _navigationStore.ShowError("Regla de Caja: El pago en efectivo exige un turno de caja abierto.");
            return;
        }

        var creditoId = Credito.Id;
        var numero = Credito.NumeroCredito;
        var monto = MontoCobro;
        if (monto is null)
        {
            return;
        }

        decimal montoValor = monto.Value;
        _navigationStore.ShowConfirmation(
            title: "Confirmar Cobro de Cuota",
            message: $"¿Desea asentar el cobro de $ {montoValor:N2} para la operación {numero}?",
            confirmText: "Cobrar Cuota",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarCobroAsync(creditoId, numero, montoValor, medio, token)),
            isDanger: false,
            details:
            [
                ("Operación:", numero),
                ("Monto:", $"$ {montoValor:N2}"),
                ("Forma de Pago:", medio.Nombre),
                ("Turno de Caja:", TurnoActivo != null ? "Abierto" : "N/A"),
            ]);
        await Task.CompletedTask;
    }

    [RelayCommand(CanExecute = nameof(PuedeReversar))]
    private async Task ReversarAsync(CancellationToken ct)
    {
        if (Credito is null)
        {
            _navigationStore.ShowError("Consulte un crédito primero.");
            return;
        }

        if (TurnoActivo is null)
        {
            _navigationStore.ShowError("Se requiere un turno de caja abierto para registrar la reversión del pago.");
            return;
        }

        if (!ValidarMotivoReversion())
        {
            ReversarCommand.NotifyCanExecuteChanged();
            return;
        }

        var creditoId = Credito.Id;
        var numero = Credito.NumeroCredito;
        var motivo = MotivoReversion.Trim();
        _navigationStore.ShowConfirmation(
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
            _navigationStore.SolicitarNavegacion(Rutas.Prestamos);
            return;
        }

        _navigationStore.SolicitarNavegacion(Rutas.Prestamos, new CreditoParams(Credito.Id));
    }

    private async Task CargarAsync(Guid creditoId, CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new ObtenerCredito(creditoId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            Credito = r.Valor;
            MontoCobro = Credito.ProximaCuota?.Total;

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

    private async Task EjecutarCobroAsync(Guid creditoId, string numero, decimal monto, MedioPagoDto medio, CancellationToken ct)
    {
        _navigationStore.CloseModal();

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var turnoId = medio.EsEfectivo ? TurnoActivo?.Id : null;

            var r = await _mediador.Send(new PagarCuota(
                creditoId, monto, medio.Id, usuarioId, turnoId,
                string.IsNullOrWhiteSpace(Referencia) ? null : Referencia.Trim(),
                string.IsNullOrWhiteSpace(Banco) ? null : Banco.Trim(),
                PermitirExcedente), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess($"Pago de $ {monto:N2} acreditado y contabilizado exitosamente.");
            _navigationStore.SolicitarNavegacion(Rutas.Prestamos, new CreditoParams(creditoId));
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Procesando pago y asiento contable de cartera...");
    }

    private async Task EjecutarReversionAsync(Guid creditoId, string numero, string motivo, CancellationToken ct)
    {
        _navigationStore.CloseModal();

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;

            var r = await _mediador.Send(new ReversarPagoCredito(creditoId, motivo, usuarioId, TurnoActivo!.Id), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess("¡Último pago reversado exitosamente! Las cuotas fueron restauradas.");
            _navigationStore.SolicitarNavegacion(Rutas.Prestamos, new CreditoParams(creditoId));
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Reversando pago y reabriendo cuotas...");
    }
}
