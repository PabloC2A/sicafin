using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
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
using SICAFIN.Desktop.Navigation.Routes;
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
    private decimal? _montoReembolso;

    [ObservableProperty]
    private TransaccionDto? _ultimoCobro;

    [ObservableProperty]
    private Guid _idUltimoCobro;

    [ObservableProperty]
    private bool _mostrarRecibo;

    public string ProximaCuotaTexto => Credito?.ProximaCuota is { } cuota
        ? $"Cuota {cuota.Numero} · vence {cuota.Vencimiento:dd/MM/yyyy} · pendiente $ {cuota.SaldoPendiente:N2}"
        : "Sin cuotas pendientes";

    // Desglose de la próxima cuota para el hero de cobro (solo lectura).
    public decimal CuotaCapital => Credito?.ProximaCuota?.CapitalPendiente ?? 0m;

    public decimal CuotaInteres => Credito?.ProximaCuota?.InteresPendiente ?? 0m;

    public decimal CuotaTotal => Credito?.ProximaCuota?.SaldoPendiente ?? 0m;
    public decimal CuotaMora => Credito?.ProximaCuota?.MoraPendiente ?? 0m;
    public decimal CuotaCargos => Credito?.ProximaCuota?.CargosPendientes ?? 0m;
    public decimal SobrepagoRecibo { get; private set; }
    public bool HayUltimoPagoReversible => Credito?.Transacciones is { Count: > 0 } t && t[^1].Tipo == "Pago";
    public bool HaySaldoAFavor => Credito?.SaldoAFavor > 0m;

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

            if (Credito?.TotalAdeudado is { } deuda && MontoCobro > deuda)
                return PermitirExcedente
                    ? $"Valor a favor: $ {MontoCobro - deuda:N2}"
                    : "Supera la deuda total: autorice el valor a favor o ajuste el importe";
            return $"Abono a cuotas siguientes: $ {diferencia:N2}";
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

            return Credito?.TotalAdeudado is { } deuda && MontoCobro > deuda && !PermitirExcedente ? "error" : "success";
        }
    }

    public bool MostrarAutorizacionExcedente =>
        PermitirExcedente || Credito?.TotalAdeudado is { } deuda && MontoCobro > deuda;

    public string MedioPagoResumen => MedioPagoNombre ?? "Sin seleccionar";

    /// <summary>Efectivo elegido sin turno abierto: se avisa antes de cobrar.</summary>
    public bool NecesitaTurno =>
        MediosPago.FirstOrDefault(m => m.Id == MedioPagoId)?.EsEfectivo == true && TurnoActivo is null;

    public string CajeroActual => _sesion.UsuarioId;

    public string CodigoRecibo => IdUltimoCobro == Guid.Empty
        ? string.Empty
        : $"N° {IdUltimoCobro.ToString()[..8].ToUpperInvariant()}";

    public CreditoCobranzaViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore, IDialogService? dialogos = null)
    {
        BusyMessage = "Procesando cobro...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        _dialogos = dialogos;
    }

    partial void OnCreditoChanged(CreditoDto? value)
    {
        OnPropertyChanged(nameof(MostrarSelectorCredito));
        OnPropertyChanged(nameof(PuedeElegirOtroCredito));
        OnPropertyChanged(nameof(ProximaCuotaTexto));
        OnPropertyChanged(nameof(CuotaCapital));
        OnPropertyChanged(nameof(CuotaInteres));
        OnPropertyChanged(nameof(CuotaTotal));
        OnPropertyChanged(nameof(CuotaMora));
        OnPropertyChanged(nameof(CuotaCargos));
        MontoReembolso = value?.SaldoAFavor > 0m ? value.SaldoAFavor : null;
        OnPropertyChanged(nameof(HayUltimoPagoReversible));
        OnPropertyChanged(nameof(HaySaldoAFavor));
        OnPropertyChanged(nameof(HayCuotaPendiente));
        OnPropertyChanged(nameof(DiferenciaCobro));
        OnPropertyChanged(nameof(TextoCobertura));
        OnPropertyChanged(nameof(KindCobertura));
        OnPropertyChanged(nameof(MostrarAutorizacionExcedente));
    }

    protected override void AlCambiarMedioPago()
    {
        OnPropertyChanged(nameof(NecesitaTurno));
        OnPropertyChanged(nameof(MedioPagoResumen));
        ConfirmarCobroCommand.NotifyCanExecuteChanged();
        ReembolsarFavorCommand.NotifyCanExecuteChanged();
    }

    partial void OnMontoCobroChanged(decimal? value)
    {
        RevalidarSiTieneError(nameof(MontoCobro), ValidarMontoCobro);
        OnPropertyChanged(nameof(DiferenciaCobro));
        OnPropertyChanged(nameof(TextoCobertura));
        OnPropertyChanged(nameof(KindCobertura));
        OnPropertyChanged(nameof(MostrarAutorizacionExcedente));
        ConfirmarCobroCommand.NotifyCanExecuteChanged();
    }

    partial void OnPermitirExcedenteChanged(bool value)
    {
        OnPropertyChanged(nameof(TextoCobertura));
        OnPropertyChanged(nameof(KindCobertura));
        OnPropertyChanged(nameof(MostrarAutorizacionExcedente));
    }

    partial void OnMotivoReversionChanged(string value)
    {
        RevalidarSiTieneError(nameof(MotivoReversion), ValidarMotivoReversion);
        ReversarCommand.NotifyCanExecuteChanged();
    }

    partial void OnMontoReembolsoChanged(decimal? value)
    {
        RevalidarSiTieneError(nameof(MontoReembolso), ValidarMontoReembolso);
        ReembolsarFavorCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Solo errores de su sección: el motivo de reversión no bloquea el cobro.</summary>
    private bool PuedeCobrar() =>
        ObtenerError(nameof(MontoCobro)) is null
        && ObtenerError(nameof(MedioPagoId)) is null
        && ObtenerError(nameof(Referencia)) is null;

    /// <summary>Solo errores de su sección: un cobro inválido no bloquea la reversión.</summary>
    private bool PuedeReversar() => ObtenerError(nameof(MotivoReversion)) is null;

    private bool PuedeReembolsarFavor() =>
        ObtenerError(nameof(MontoReembolso)) is null
        && ObtenerError(nameof(MedioPagoId)) is null;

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

    private bool ValidarMontoReembolso()
    {
        var saldo = Credito?.SaldoAFavor ?? 0m;
        var valido = MontoReembolso is > 0m && MontoReembolso <= saldo;
        AsignarError(nameof(MontoReembolso), valido
            ? null
            : saldo <= 0m
                ? "El crédito no tiene saldo a favor disponible."
                : $"Ingrese un valor mayor a cero y máximo $ {saldo:N2}.");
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
            _navigationStore.MostrarError("Consulte un crédito activo primero.");
            return;
        }

        if (!Credito.PuedeCobrarse)
        {
            _navigationStore.MostrarError($"La operación se encuentra en estado '{Credito.Estado}'. Solo se cobran cuotas a créditos activos.");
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
            _navigationStore.MostrarError("El pago en efectivo necesita un turno de caja abierto.");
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
            title: "Confirmar cobro de cuota",
            message: $"¿Desea asentar el cobro de $ {montoValor:N2} para la operación {numero}?",
            confirmText: "Cobrar cuota",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarCobroAsync(creditoId, numero, montoValor, medio, token)),
            isDanger: false,
            details:
            [
                ("Operación:", numero),
                ("Monto:", $"$ {montoValor:N2}"),
                ("Forma de pago:", medio.Nombre),
                ("Turno de caja:", TurnoActivo != null ? "Abierto" : "No aplica"),
            ]);
        await Task.CompletedTask;
    }

    [RelayCommand(CanExecute = nameof(PuedeReversar))]
    private async Task ReversarAsync(CancellationToken ct)
    {
        if (Credito is null)
        {
            _navigationStore.MostrarError("Consulte un crédito primero.");
            return;
        }

        if (TurnoActivo is null)
        {
            _navigationStore.MostrarError("Para devolver el pago se necesita un turno de caja abierto.");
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
            title: "Reversión del último pago",
            message: $"¿Confirma la anulación del último pago realizado en el crédito {numero}? Se restaurarán sus abonos y se creará el movimiento contrario.",
            confirmText: "Reversar pago",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarReversionAsync(creditoId, numero, motivo, token)),
            isDanger: true,
            details:
            [
                ("Operación:", numero),
                ("Motivo:", motivo),
            ]);
        await Task.CompletedTask;
    }

    [RelayCommand(CanExecute = nameof(PuedeReembolsarFavor))]
    private async Task ReembolsarFavorAsync(CancellationToken ct)
    {
        if (Credito is null)
        {
            _navigationStore.MostrarError("Consulte un crédito primero.");
            return;
        }

        var valido = ValidarMontoReembolso();
        valido &= ValidarMedioPago();
        if (!valido)
        {
            ReembolsarFavorCommand.NotifyCanExecuteChanged();
            return;
        }

        var medio = MediosPago.First(m => m.Id == MedioPagoId);
        if (medio.EsEfectivo && TurnoActivo is null)
        {
            _navigationStore.MostrarError("El reembolso en efectivo necesita un turno de caja abierto.");
            return;
        }

        var monto = MontoReembolso!.Value;
        var creditoId = Credito.Id;
        var numero = Credito.NumeroCredito;
        _navigationStore.ShowConfirmation(
            title: "Reembolsar saldo a favor",
            message: $"¿Confirma entregar $ {monto:N2} del saldo a favor del crédito {numero}? Las cuotas no cambiarán.",
            confirmText: "Confirmar reembolso",
            confirmCommand: new AsyncRelayCommand(token => EjecutarReembolsoAsync(creditoId, monto, medio, token)),
            isDanger: true,
            details:
            [
                ("Operación:", numero),
                ("Monto:", $"$ {monto:N2}"),
                ("Forma de pago:", medio.Nombre),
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
        MontoCobro = Credito?.ProximaCuota?.SaldoPendiente;
        PermitirExcedente = false;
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
            ct.ThrowIfCancellationRequested();
            if (!r.EsExitoso)
            {
                ErrorCarga = "No se pudo consultar el crédito. Intente nuevamente desde su ficha; los datos previos se conservan si existen.";
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            Credito = r.Valor;
            await CargarAlternativasAsync(Credito, ct);
            MontoCobro = Credito.ProximaCuota?.SaldoPendiente;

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

            var ultimaSecuencia = Credito?.Transacciones.Select(t => t.Secuencia).DefaultIfEmpty().Max() ?? 0;
            var transaccionesPrevias = Credito?.Transacciones.Count ?? 0;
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
                var nuevas = det.Valor.Transacciones.Any(t => t.Secuencia > 0)
                    ? det.Valor.Transacciones.Where(t => t.Secuencia > ultimaSecuencia).ToList()
                    : det.Valor.Transacciones.Skip(transaccionesPrevias).ToList();
                var pago = nuevas.LastOrDefault(t => t.Tipo == "Pago");
                SobrepagoRecibo = nuevas.Where(t => t.Tipo == "Sobrepago").Sum(t => t.Monto);
                OnPropertyChanged(nameof(SobrepagoRecibo));
                UltimoCobro = pago is null ? null : pago with { Monto = monto };
            }
            else
            {
                UltimoCobro = null;
                ErrorCarga = "El cobro se registró, pero no se pudo cargar su comprobante. Consulte la ficha antes de realizar otro pago.";
                _navigationStore.MostrarError(ErrorCarga);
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

            _navigationStore.MostrarExito("Último pago reversado. Sus abonos a las cuotas fueron restaurados.");
            _navigationStore.IrACreditos(creditoId);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Reversando pago y reabriendo cuotas...");
    }

    private async Task EjecutarReembolsoAsync(Guid creditoId, decimal monto, MedioPagoDto medio, CancellationToken ct)
    {
        _navigationStore.CloseModal();

        await EjecutarOperacionAsync(async () =>
        {
            var turnoId = TurnoIdParaEfectivo(medio.EsEfectivo);
            var r = await _mediador.Send(new ReembolsarFavor(
                creditoId, monto, medio.Id, _sesion.UsuarioId, turnoId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.MostrarExito($"Se reembolsaron $ {monto:N2}. Las cuotas del crédito no cambiaron.");
            _navigationStore.IrACreditos(creditoId);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Registrando reembolso y movimiento contable...");
    }
}
