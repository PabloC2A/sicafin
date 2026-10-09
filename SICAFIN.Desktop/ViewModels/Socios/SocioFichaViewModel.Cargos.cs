using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Desktop.Presentation.Messages;
using SICAFIN.Desktop.Presentation.Validation;

namespace SICAFIN.Desktop.ViewModels.Socios;

/// <summary>
/// Tab Cargos: aplicar cargos al socio y cobrar, exonerar o anular los
/// cargos pendientes.
/// </summary>
public sealed partial class SocioFichaViewModel
{
    public ObservableCollection<CargoDto> CargosCatalogo { get; } = [];
    public ObservableCollection<MedioPagoDto> MediosPagoCobro { get; } = [];

    [ObservableProperty] private Guid _dlgCargoId;
    [ObservableProperty] private DateOnly? _dlgCargoVencimiento;

    [ObservableProperty] private Guid _dlgCobroCargoId;
    [ObservableProperty] private string _dlgCobroCargoNombre = string.Empty;
    [ObservableProperty] private decimal _dlgCobroSaldo;
    [ObservableProperty] private decimal? _dlgCobroMonto;
    [ObservableProperty] private Guid _dlgCobroMedioId;
    [ObservableProperty] private string? _dlgCobroReferencia;
    [ObservableProperty] private string? _dlgCobroBanco;
    [ObservableProperty] private string _dlgCobroMotivo = string.Empty;
    [ObservableProperty] private TurnoCajaDto? _turnoCobro;

    public bool CobroRequiereBancoYReferencia =>
        MediosPagoCobro.FirstOrDefault(m => m.Id == DlgCobroMedioId) is { EsEfectivo: false };

    public string TurnoCobroTexto => TurnoCobro is null
        ? "Sin turno abierto (solo pagos sin efectivo)"
        : TextosComunes.TurnoAbierto;

    public DateTime? DlgCargoVencimientoFecha
    {
        get => DlgCargoVencimiento?.ToDateTime(TimeOnly.MinValue);
        set => DlgCargoVencimiento = value.HasValue ? DateOnly.FromDateTime(value.Value) : null;
    }

    partial void OnDlgCargoVencimientoChanged(DateOnly? value) => OnPropertyChanged(nameof(DlgCargoVencimientoFecha));
    partial void OnDlgCobroMedioIdChanged(Guid value) => OnPropertyChanged(nameof(CobroRequiereBancoYReferencia));
    partial void OnTurnoCobroChanged(TurnoCajaDto? value) => OnPropertyChanged(nameof(TurnoCobroTexto));

    // ── Aplicar cargo ────────────────────────────────────────
    [RelayCommand]
    private async Task AbrirAplicarCargoAsync(CancellationToken ct)
    {
        if (Detalle is null)
        {
            return;
        }

        await CargarCatalogoCargosAsync(ct);
        DlgCargoId = Guid.Empty;
        DlgCargoVencimiento = null;
        _dialogos.MostrarDialogoSocio(
            this, "Aplicar cargo", "Cargo al socio. El cobro se realiza en Ventanilla.",
            ModoDialogoSocio.Cargo, ConfirmarAplicarCargoCommand, CancelarDialogoCommand);
    }

    [RelayCommand]
    private async Task ConfirmarAplicarCargoAsync(CancellationToken ct)
    {
        if (Detalle is null)
        {
            return;
        }

        if (DlgCargoId == Guid.Empty)
        {
            _navigationStore.MostrarError("Elija un cargo del catálogo.");
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new AplicarCargo(
                Detalle.Id, DlgCargoId, UsuarioActual(), DlgCargoVencimiento), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.MostrarExito("Cargo aplicado correctamente.");
            await CargarCargosAsync(Detalle.Id, ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    // ── Cobro / exoneración / anulación de cargos ────────────
    [RelayCommand]
    private async Task AbrirCobroCargoAsync(Guid cargoId, CancellationToken ct)
    {
        var cargo = Cargos.FirstOrDefault(c => c.Id == cargoId);
        if (cargo is null || !cargo.AdmiteAbonos)
        {
            _navigationStore.MostrarError("El cargo no admite cobros.");
            return;
        }

        await CargarMediosCobroAsync(ct);
        DlgCobroCargoId = cargo.Id;
        DlgCobroCargoNombre = cargo.Nombre;
        DlgCobroSaldo = cargo.SaldoPendiente;
        DlgCobroMonto = cargo.SaldoPendiente;
        DlgCobroReferencia = null;
        DlgCobroBanco = null;
        DlgCobroMotivo = string.Empty;
        _dialogos.MostrarDialogoSocio(
            this, "Cobrar cargo", $"$ {cargo.SaldoPendiente:N2} pendientes · {cargo.Nombre}",
            ModoDialogoSocio.CobroCargo, ConfirmarCobroCargoCommand, CancelarDialogoCommand, "Cobrar");
    }

    [RelayCommand]
    private async Task ConfirmarCobroCargoAsync(CancellationToken ct)
    {
        if (Detalle is null)
        {
            return;
        }

        if (DlgCobroMonto is null or <= 0)
        {
            _navigationStore.MostrarError(TextosValidacion.MontoMayorACero("monto a cobrar"));
            return;
        }

        if (DlgCobroMonto > DlgCobroSaldo)
        {
            _navigationStore.MostrarError($"El cobro no puede superar el saldo pendiente ($ {DlgCobroSaldo:N2}).");
            return;
        }

        var medio = MediosPagoCobro.FirstOrDefault(m => m.Id == DlgCobroMedioId);
        if (medio is null)
        {
            _navigationStore.MostrarError(TextosValidacion.ElijaFormaPago);
            return;
        }

        if (medio.EsEfectivo && TurnoCobro is null)
        {
            _navigationStore.MostrarError("El cobro en efectivo necesita un turno de caja abierto.");
            return;
        }

        if (!medio.EsEfectivo && string.IsNullOrWhiteSpace(DlgCobroReferencia))
        {
            _navigationStore.MostrarError("Para cobros sin efectivo escriba el número de referencia o comprobante.");
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new PagarCargo(
                DlgCobroCargoId, DlgCobroMonto.Value, medio.Id, UsuarioActual(),
                TurnoCaja.TurnoIdParaEfectivo(TurnoCobro, medio.EsEfectivo),
                string.IsNullOrWhiteSpace(DlgCobroReferencia) ? null : DlgCobroReferencia.Trim(),
                string.IsNullOrWhiteSpace(DlgCobroBanco) ? null : DlgCobroBanco.Trim()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.MostrarExito($"Cargo cobrado por $ {DlgCobroMonto:N2}.");
            await CargarCargosAsync(Detalle.Id, ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private async Task AbrirExonerarCargoAsync(Guid cargoId, CancellationToken ct)
    {
        var cargo = Cargos.FirstOrDefault(c => c.Id == cargoId);
        if (cargo is null || !cargo.AdmiteAbonos)
        {
            _navigationStore.MostrarError("El cargo no admite exoneración.");
            return;
        }

        await CargarMediosCobroAsync(ct);
        DlgCobroCargoId = cargo.Id;
        DlgCobroCargoNombre = cargo.Nombre;
        DlgCobroSaldo = cargo.SaldoPendiente;
        DlgCobroMonto = cargo.SaldoPendiente;
        DlgCobroMotivo = string.Empty;
        _dialogos.MostrarDialogoSocio(
            this, "Exonerar cargo", $"$ {cargo.SaldoPendiente:N2} pendientes · {cargo.Nombre}",
            ModoDialogoSocio.ExonerarCargo, ConfirmarExonerarCargoCommand, CancelarDialogoCommand, "Exonerar");
    }

    [RelayCommand]
    private async Task ConfirmarExonerarCargoAsync(CancellationToken ct)
    {
        if (Detalle is null)
        {
            return;
        }

        if (DlgCobroMonto is null or <= 0)
        {
            _navigationStore.MostrarError("El monto a exonerar debe ser mayor a $ 0.00.");
            return;
        }

        if (DlgCobroMonto > DlgCobroSaldo)
        {
            _navigationStore.MostrarError($"La exoneración no puede superar el saldo pendiente ($ {DlgCobroSaldo:N2}).");
            return;
        }

        if (string.IsNullOrWhiteSpace(DlgCobroMotivo))
        {
            _navigationStore.MostrarError("La exoneración exige motivo (auditoría).");
            return;
        }

        var medio = MediosPagoCobro.FirstOrDefault(m => m.Id == DlgCobroMedioId);
        if (medio is null)
        {
            _navigationStore.MostrarError("Elija la forma de pago asociada.");
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new ExonerarCargo(
                DlgCobroCargoId, DlgCobroMonto.Value, DlgCobroMotivo.Trim(), medio.Id, UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.MostrarExito($"Cargo exonerado por $ {DlgCobroMonto:N2}.");
            await CargarCargosAsync(Detalle.Id, ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private void AbrirAnularCargo(Guid cargoId)
    {
        var cargo = Cargos.FirstOrDefault(c => c.Id == cargoId);
        if (cargo is null || !cargo.EstaPendiente)
        {
            _navigationStore.MostrarError("El cargo no se puede anular.");
            return;
        }

        if (cargo.MontoPagado > 0 || cargo.MontoExonerado > 0)
        {
            _navigationStore.MostrarError("El cargo tiene abonos; no se puede anular.");
            return;
        }

        DlgCobroCargoId = cargo.Id;
        DlgCobroCargoNombre = cargo.Nombre;
        DlgCobroSaldo = cargo.SaldoPendiente;
        DlgCobroMotivo = string.Empty;
        _dialogos.MostrarDialogoSocio(
            this, "Anular cargo", cargo.Nombre,
            ModoDialogoSocio.AnularCargo, ConfirmarAnularCargoCommand, CancelarDialogoCommand, "Anular");
    }

    [RelayCommand]
    private async Task ConfirmarAnularCargoAsync(CancellationToken ct)
    {
        if (Detalle is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(DlgCobroMotivo))
        {
            _navigationStore.MostrarError("La anulación exige motivo.");
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new AnularCargo(
                DlgCobroCargoId, DlgCobroMotivo.Trim(), UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.MostrarExito("Cargo anulado.");
            await CargarCargosAsync(Detalle.Id, ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    private async Task CargarMediosCobroAsync(CancellationToken ct)
    {
        try
        {
            if (await TurnoCaja.CargarMediosAsync(_mediador, MediosPagoCobro, ct))
            {
                DlgCobroMedioId = TurnoCaja.IdEfectivoPorDefecto(MediosPagoCobro);
            }

            var turno = await TurnoCaja.CargarTurnoAsync(_mediador, ct);
            if (turno is not null)
            {
                TurnoCobro = turno;
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore.MostrarErrorInesperado(ex, "No se pudieron cargar las formas de cobro");
        }
    }

    private async Task CargarCatalogoCargosAsync(CancellationToken ct)
    {
        if (CargosCatalogo.Count > 0)
        {
            return;
        }

        try
        {
            var r = await _mediador.Send(new ListarCargos(SoloActivos: true), ct);
            if (r.EsExitoso)
            {
                CargosCatalogo.Clear();
                foreach (var c in r.Valor)
                {
                    CargosCatalogo.Add(c);
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore.MostrarErrorInesperado(ex, "No se pudo cargar el catálogo de cargos");
        }
    }
}
