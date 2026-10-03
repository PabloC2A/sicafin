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
public sealed partial class CreditoCobranzaViewModel : MediosPagoBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;

    [ObservableProperty]
    private CreditoDto? _credito;

    [ObservableProperty]
    private decimal? _montoCobro;

    [ObservableProperty]
    private bool _permitirExcedente;

    [ObservableProperty]
    private string _motivoReversion = string.Empty;

    [ObservableProperty]
    private TransaccionDto? _ultimoCobro;

    [ObservableProperty]
    private Guid _idUltimoCobro;

    [ObservableProperty]
    private bool _mostrarRecibo;

    public string ProximaCuotaTexto => Credito?.ProximaCuota is { } cuota
        ? $"Cuota {cuota.Numero} · vence {cuota.Vencimiento:dd/MM/yyyy} · $ {cuota.Total:N2}"
        : "Sin cuotas pendientes";

    // Desglose de la próxima cuota para el hero de cobro (solo lectura).
    public decimal CuotaCapital => Credito?.ProximaCuota?.Capital ?? 0m;

    public decimal CuotaInteres => Credito?.ProximaCuota?.Interes ?? 0m;

    public decimal CuotaTotal => Credito?.ProximaCuota?.Total ?? 0m;

    public bool HayCuotaPendiente => Credito?.ProximaCuota is not null;

    /// <summary>Diferencia entre lo digitado y la cuota (cubre / falta / excede).</summary>
    public decimal DiferenciaCobro => (MontoCobro ?? 0m) - CuotaTotal;

    public string TextoCobertura
    {
        get
        {
            if (!HayCuotaPendiente)
            {
                return "Sin cuotas pendientes";
            }

            if (MontoCobro is null or <= 0)
            {
                return "Digite el monto a cobrar";
            }

            var diferencia = DiferenciaCobro;
            if (diferencia == 0)
            {
                return "Cubre la cuota exacta";
            }

            if (diferencia < 0)
            {
                return $"Faltan $ {-diferencia:N2} para la cuota";
            }

            return PermitirExcedente
                ? $"Exceden $ {diferencia:N2} (abono extra)"
                : $"Exceden $ {diferencia:N2} (marque excedente o ajuste)";
        }
    }

    public string KindCobertura
    {
        get
        {
            if (!HayCuotaPendiente || MontoCobro is null or <= 0)
            {
                return "info";
            }

            var diferencia = DiferenciaCobro;
            if (diferencia == 0)
            {
                return "success";
            }

            if (diferencia < 0)
            {
                return "warning";
            }

            return PermitirExcedente ? "success" : "error";
        }
    }

    /// <summary>Efectivo elegido sin turno abierto: se avisa antes de cobrar.</summary>
    public bool NecesitaTurno =>
        MediosPago.FirstOrDefault(m => m.Id == MedioPagoId)?.EsEfectivo == true && TurnoActivo is null;

    public string CajeroActual => _sesion.UsuarioId;

    public string CodigoRecibo => IdUltimoCobro == Guid.Empty
        ? string.Empty
        : $"N° {IdUltimoCobro.ToString()[..8].ToUpperInvariant()}";

    public CreditoCobranzaViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore)
    {
        BusyMessage = "Procesando cobro...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
    }

    partial void OnCreditoChanged(CreditoDto? value)
    {
        OnPropertyChanged(nameof(ProximaCuotaTexto));
        OnPropertyChanged(nameof(CuotaCapital));
        OnPropertyChanged(nameof(CuotaInteres));
        OnPropertyChanged(nameof(CuotaTotal));
        OnPropertyChanged(nameof(HayCuotaPendiente));
        OnPropertyChanged(nameof(DiferenciaCobro));
        OnPropertyChanged(nameof(TextoCobertura));
        OnPropertyChanged(nameof(KindCobertura));
    }

    protected override void AlCambiarMedioPago()
    {
        OnPropertyChanged(nameof(NecesitaTurno));
        ConfirmarCobroCommand.NotifyCanExecuteChanged();
    }

    partial void OnMontoCobroChanged(decimal? value)
    {
        RevalidarSiTieneError(nameof(MontoCobro), ValidarMontoCobro);
        OnPropertyChanged(nameof(DiferenciaCobro));
        OnPropertyChanged(nameof(TextoCobertura));
        OnPropertyChanged(nameof(KindCobertura));
        ConfirmarCobroCommand.NotifyCanExecuteChanged();
    }

    partial void OnPermitirExcedenteChanged(bool value)
    {
        OnPropertyChanged(nameof(TextoCobertura));
        OnPropertyChanged(nameof(KindCobertura));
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
        return ValidarMontoPositivo(MontoCobro, nameof(MontoCobro), "monto a pagar");
    }

    private bool ValidarMotivoReversion()
    {
        bool valido = !string.IsNullOrWhiteSpace(MotivoReversion);
        AsignarError(nameof(MotivoReversion), valido ? null : "Indique por qué se devuelve el pago.");
        return valido;
    }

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
            _navigationStore.ShowError("El pago en efectivo necesita un turno de caja abierto.");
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
            _navigationStore.ShowError("Para devolver el pago se necesita un turno de caja abierto.");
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
            title: "Devolución del pago",
            message: $"¿Confirma la anulación del último pago realizado en el crédito {numero}? Se reabrirán las cuotas y se creará el movimiento contrario.",
            confirmText: "Devolver pago",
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
    private void UsarMontoCuota()
    {
        if (CuotaTotal > 0)
        {
            MontoCobro = CuotaTotal;
        }
    }

    [RelayCommand]
    private void IrATurno() => _navigationStore.IrATurno();

    [RelayCommand]
    private void NuevoCobro()
    {
        MostrarRecibo = false;
        UltimoCobro = null;
        IdUltimoCobro = Guid.Empty;
        MontoCobro = Credito?.ProximaCuota?.Total;
    }

    [RelayCommand]
    private void Volver()
    {
        if (Credito is null)
        {
            _navigationStore.IrACreditos();
            return;
        }

        _navigationStore.IrACreditos(Credito.Id);
    }

    private async Task CargarAsync(Guid creditoId, CancellationToken ct)
    {
        ErrorCarga = null;
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new ObtenerCredito(creditoId), ct);
            if (!r.EsExitoso)
            {
                ErrorCarga = "No se pudo consultar el crédito. Intente nuevamente desde su ficha; los datos previos se conservan si existen.";
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            Credito = r.Valor;
            MontoCobro = Credito.ProximaCuota?.Total;

            await CargarMediosPagoAsync(_mediador, ct);

            await CargarTurnoAsync(_mediador, ct);
            OnPropertyChanged(nameof(NecesitaTurno));
        }, _navigationStore.MostrarErrorInesperado);
    }

    private async Task EjecutarCobroAsync(Guid creditoId, string numero, decimal monto, MedioPagoDto medio, CancellationToken ct)
    {
        _navigationStore.CloseModal();

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var turnoId = TurnoIdParaEfectivo(medio.EsEfectivo);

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

            // Comprobante: recarga de solo lectura para mostrar lo aplicado.
            var det = await _mediador.Send(new ObtenerCredito(creditoId), ct);
            if (det.EsExitoso)
            {
                Credito = det.Valor;
                UltimoCobro = det.Valor.Transacciones is { Count: > 0 } transacciones ? transacciones[^1] : null;
            }

            IdUltimoCobro = r.Valor;
            MostrarRecibo = true;
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Procesando pago y movimiento contable del crédito...");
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
            _navigationStore.IrACreditos(creditoId);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Reversando pago y reabriendo cuotas...");
    }
}
