using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Desktop.Presentation.Lifecycle;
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
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Desktop.ViewModels.Creditos;

/// <summary>
/// Cobro de cuotas en ventanilla y reversión del último pago.
/// </summary>
public sealed partial class CreditoCobranzaViewModel : MediosPagoBase
{
    private long _revisionCarga;
    private Func<bool> CapturarContexto()
    {
        var vida = TokenVida;
        var version = _sesion.Version;
        var revision = _revisionCarga;
        var credito = Credito?.Id;
        return () => !vida.IsCancellationRequested && version == _sesion.Version && revision == _revisionCarga && credito == Credito?.Id;
    }

    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
    {
        var contexto = CapturarContexto();
        return SolicitudVigente.EnviarAsync(_mediador, solicitud, _sesion, contexto, TokenVida, ct);
    }

    private IAsyncRelayCommand CrearConfirmacionVigente(Func<CancellationToken, Task> ejecutar)
    {
        var contexto = CapturarContexto();
        return ConfirmacionVigente.Crear(_sesion, ejecutar, () => contexto() && !IsBusy, TokenVida);
    }

    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly ObservadorSesion _observadorSesion;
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
        ? $"Cuota {cuota.Numero} · vence {cuota.Vencimiento.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture)} · pendiente $ {cuota.SaldoPendiente:N2}"
        : "Sin cuotas pendientes";

    // Desglose de la próxima cuota para el hero de cobro (solo lectura).
    public decimal CuotaCapital => Credito?.ProximaCuota?.CapitalPendiente ?? 0m;

    public decimal CuotaInteres => Credito?.ProximaCuota?.InteresPendiente ?? 0m;

    public decimal CuotaTotal => Credito?.ProximaCuota?.SaldoPendiente ?? 0m;
    public decimal CuotaMora => Credito?.ProximaCuota?.MoraPendiente ?? 0m;
    public decimal CuotaCargos => Credito?.ProximaCuota?.CargosPendientes ?? 0m;
    public decimal SobrepagoRecibo { get; private set; }
    public bool HayUltimoPagoReversible => Credito?.PuedeReversarUltimoPago == true;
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

    public string CodigoRecibo => UltimoCobro is { Secuencia: > 0 } pago ? $"Pago {pago.Secuencia} · {Credito?.NumeroCredito}" : string.Empty;

    public CreditoCobranzaViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore, IDialogService? dialogos = null)
    {
        BusyMessage = "Procesando cobro...";
        _mediador = mediador;
        _sesion = sesion;
        _observadorSesion = new ObservadorSesion(sesion, NotificarAccionesDisponibles);
        _navigationStore = navigationStore;
        _dialogos = dialogos;
    }

    protected override void AlActivar() => _observadorSesion.Iniciar();

    protected override void AlDesactivar() => _observadorSesion.Detener();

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
        PuedeUsarCredito && MostrarFormularioCobro && ObtenerError(nameof(MontoCobro)) is null
        && ObtenerError(nameof(MedioPagoId)) is null
        && ObtenerError(nameof(Referencia)) is null;

    /// <summary>Solo errores de su sección: un cobro inválido no bloquea la reversión.</summary>
    private bool PuedeReversar() => PuedeUsarCredito && HayUltimoPagoReversible
        && _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.CreditosAprobar) && ObtenerError(nameof(MotivoReversion)) is null;

    private bool PuedeReembolsarFavor() =>
        PuedeUsarCredito && _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.CreditosAprobar) && ObtenerError(nameof(MontoReembolso)) is null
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
        if (IsBusy || _requiereRecarga || MostrarRecibo || HayErrorCarga || !TienePermisoCobro) return;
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
        var referencia = !medio.EsEfectivo && !string.IsNullOrWhiteSpace(Referencia) ? Referencia.Trim() : null;
        var banco = !medio.EsEfectivo && !string.IsNullOrWhiteSpace(Banco) ? Banco.Trim() : null;
        var turno = medio.EsEfectivo ? TurnoActivo?.Id : null;
        var previo = Credito;
        var comando = new PagarCuota(creditoId, montoValor, medio.Id, _sesion.UsuarioId, turno, referencia, banco, PermitirExcedente);
        _navigationStore.ShowConfirmation(
            title: "Confirmar cobro de cuota",
            message: $"¿Desea asentar el cobro de $ {montoValor:N2} para la operación {numero}?",
            confirmText: "Cobrar cuota",
            confirmCommand: CrearConfirmacionCobranza(comando, creditoId, SICAFIN.Domain.Seguridad.Permisos.AhorrosOperar, token => ConsultarReciboAsync(previo, montoValor, token), turno),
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
        if (IsBusy || _requiereRecarga || HayErrorCarga || !_sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.CreditosAprobar)) return;
        if (Credito is null)
        {
            _navigationStore.MostrarError("Consulte un crédito primero.");
            return;
        }

        if (Credito.UltimoPagoReversible is not { } pago) return;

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
        var esSobrepago = pago.Tipo == nameof(TipoTransaccionCredito.Sobrepago);
        var tipo = esSobrepago ? "Valor a favor" : "Pago de cuota";
        var comando = new ReversarPagoCredito(creditoId, motivo, _sesion.UsuarioId, TurnoActivo.Id)
        {
            SecuenciaPagoRevisado = pago.Secuencia,
        };
        _navigationStore.ShowConfirmation(
            title: "Reversión del último pago",
            message: esSobrepago
                ? "Se devolverá el valor a favor indicado y se registrará su reverso."
                : "Se restaurarán los abonos de este pago y se registrará su reverso.",
            confirmText: "Reversar pago",
            confirmCommand: CrearConfirmacionCobranza(comando, creditoId,
                SICAFIN.Domain.Seguridad.Permisos.CreditosAprobar, _ =>
                {
                    _navigationStore.MostrarExito(esSobrepago ? "Valor a favor reversado." : "Pago reversado. Se restauraron sus abonos a las cuotas.");
                    _navigationStore.IrACreditos(creditoId);
                    return Task.CompletedTask;
                }, TurnoActivo.Id),
            isDanger: true,
            details:
            [
                ("Operación:", numero),
                ("Movimiento:", $"{tipo} · N.º {pago.Secuencia}"),
                ("Monto:", $"$ {pago.Monto:N2}"),
                ("Fecha del movimiento:", $"{pago.Fecha:dd/MM/yyyy}"),
                ("Motivo:", motivo),
            ]);
        await Task.CompletedTask;
    }

    [RelayCommand(CanExecute = nameof(PuedeReembolsarFavor))]
    private async Task ReembolsarFavorAsync(CancellationToken ct)
    {
        if (IsBusy || _requiereRecarga || HayErrorCarga || !_sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.CreditosAprobar)) return;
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
            confirmCommand: CrearConfirmacionCobranza(new ReembolsarFavor(creditoId, monto, medio.Id, _sesion.UsuarioId, medio.EsEfectivo ? TurnoActivo?.Id : null), creditoId,
                SICAFIN.Domain.Seguridad.Permisos.CreditosAprobar, _ => { _navigationStore.MostrarExito($"Se reembolsaron $ {monto:N2}. Las cuotas del crédito no cambiaron."); _navigationStore.IrACreditos(creditoId); return Task.CompletedTask; }, medio.EsEfectivo ? TurnoActivo?.Id : null),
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

    [RelayCommand(CanExecute = nameof(PuedeNavegarACaja))]
    private void IrATurno()
    {
        if (PuedeNavegarACaja) _navigationStore.IrATurno();
    }

    [RelayCommand]
    private void NuevoCobro()
    {
        if (IsBusy) return;
        if (_requiereRecarga && MostrarRecibo) { _navigationStore.IrACreditos(Credito?.Id); return; }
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
        _revisionCarga++;
        ErrorCarga = null;
        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(new ObtenerCredito(creditoId), ct);
            ct.ThrowIfCancellationRequested();
            if (!r.EsExitoso)
            {
                ErrorCarga = "No se pudo consultar el crédito. Intente nuevamente desde su ficha; los datos previos se conservan si existen.";
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            Credito = r.Valor; _requiereRecarga = false;
            await CargarAlternativasAsync(Credito, ct);
            MontoCobro = Credito.ProximaCuota?.SaldoPendiente;

            MediosPago.Clear(); MedioPagoId = Guid.Empty;
            await CargarMediosPagoAsync(token => EnviarAsync(new SICAFIN.Application.Catalogos.Consultas.ListarMediosPago(SoloActivos: true), token), ct);
            if (MediosPago.Count == 0) ErrorCarga = "No hay medios de pago disponibles. Actualice antes de operar.";

            await CargarTurnoAsync(token => EnviarAsync(new SICAFIN.Application.Caja.Consultas.ObtenerTurnoDelOperador(), token), ct);
            OnPropertyChanged(nameof(NecesitaTurno));
        }, ex => { ErrorCarga = "No se pudo completar la consulta del crédito."; _navigationStore.MostrarErrorInesperado(ex); });
    }

    private async Task ConsultarReciboAsync(CreditoDto previo, decimal monto, CancellationToken ct)
    {
        MostrarRecibo = true; UltimoCobro = null; IdUltimoCobro = Guid.Empty;
        MontoRecibido = monto; OnPropertyChanged(nameof(MontoRecibido)); SobrepagoRecibo = 0m; OnPropertyChanged(nameof(SobrepagoRecibo));
        try
        {
            var det = await EnviarAsync(new ObtenerCredito(previo.Id), ct);
            if (det.EsExitoso)
            {
                var secuencia = previo.Transacciones.Select(t => t.Secuencia).DefaultIfEmpty().Max();
                var nuevas = det.Valor.Transacciones.Where(t => t.Secuencia > secuencia).ToArray();
                var pagos = nuevas.Where(t => t.Tipo == "Pago").ToArray();
                Credito = det.Valor; _requiereRecarga = false;
                if (pagos.Length == 1)
                {
                    UltimoCobro = pagos[0]; SobrepagoRecibo = nuevas.Where(t => t.Tipo == "Sobrepago").Sum(t => t.Monto);
                    OnPropertyChanged(nameof(SobrepagoRecibo)); return;
                }
            }
        }
        catch (OperationCanceledException) { return; }
        catch (Exception ex) when (!ct.IsCancellationRequested) { _navigationStore.RegistrarErrorInesperado(ex, "Consulta del recibo de crédito"); }
        _requiereRecarga = true;
        ErrorCarga = "El cobro se registró, pero no se pudo consultar su comprobante. Consulte la ficha antes de realizar otro pago.";
        _navigationStore.MostrarAdvertencia(ErrorCarga);
    }
}
