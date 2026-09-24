using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Clientes.Comandos;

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
        ? "Sin turno abierto (solo medios no efectivos)"
        : "Turno de caja abierto";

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
        _navigationStore.ShowModal(new SocioDialogViewModel(
            this, "Aplicar cargo", "Cargo al socio. El cobro se realiza en Ventanilla.",
            "Cargo", ConfirmarAplicarCargoCommand, CancelarDialogoCommand));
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
            _navigationStore.ShowError("Debe seleccionar un cargo del catálogo.");
            return;
        }

        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new AplicarCargo(
                Detalle.Id, DlgCargoId, UsuarioActual(), DlgCargoVencimiento), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.ShowSuccess("Cargo aplicado correctamente.");
            await CargarCargosAsync(Detalle.Id, ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    // ── Cobro / exoneración / anulación de cargos ────────────
    [RelayCommand]
    private async Task AbrirCobroCargoAsync(Guid cargoClienteId, CancellationToken ct)
    {
        var cargo = Cargos.FirstOrDefault(c => c.Id == cargoClienteId);
        if (cargo is null || cargo.Estado != "Pendiente" || cargo.SaldoPendiente <= 0)
        {
            _navigationStore.ShowError("El cargo no admite cobros.");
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
        _navigationStore.ShowModal(new SocioDialogViewModel(
            this, "Cobrar cargo", $"$ {cargo.SaldoPendiente:N2} pendientes · {cargo.Nombre}",
            "CobroCargo", ConfirmarCobroCargoCommand, CancelarDialogoCommand, "Cobrar"));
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
            _navigationStore.ShowError("El monto a cobrar debe ser mayor a $ 0.00.");
            return;
        }

        if (DlgCobroMonto > DlgCobroSaldo)
        {
            _navigationStore.ShowError($"El cobro no puede superar el saldo pendiente ($ {DlgCobroSaldo:N2}).");
            return;
        }

        var medio = MediosPagoCobro.FirstOrDefault(m => m.Id == DlgCobroMedioId);
        if (medio is null)
        {
            _navigationStore.ShowError("Seleccione la forma de pago.");
            return;
        }

        if (medio.EsEfectivo && TurnoCobro is null)
        {
            _navigationStore.ShowError("Regla de Caja: El cobro en efectivo exige un turno de caja abierto.");
            return;
        }

        if (!medio.EsEfectivo && string.IsNullOrWhiteSpace(DlgCobroReferencia))
        {
            _navigationStore.ShowError("Para cobros no en efectivo debe ingresar el número de referencia / comprobante.");
            return;
        }

        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new PagarCargo(
                DlgCobroCargoId, DlgCobroMonto.Value, medio.Id, UsuarioActual(),
                medio.EsEfectivo ? TurnoCobro?.Id : null,
                string.IsNullOrWhiteSpace(DlgCobroReferencia) ? null : DlgCobroReferencia.Trim(),
                string.IsNullOrWhiteSpace(DlgCobroBanco) ? null : DlgCobroBanco.Trim()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.ShowSuccess($"Cargo cobrado por $ {DlgCobroMonto:N2}.");
            await CargarCargosAsync(Detalle.Id, ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task AbrirExonerarCargoAsync(Guid cargoClienteId, CancellationToken ct)
    {
        var cargo = Cargos.FirstOrDefault(c => c.Id == cargoClienteId);
        if (cargo is null || cargo.Estado != "Pendiente" || cargo.SaldoPendiente <= 0)
        {
            _navigationStore.ShowError("El cargo no admite exoneración.");
            return;
        }

        await CargarMediosCobroAsync(ct);
        DlgCobroCargoId = cargo.Id;
        DlgCobroCargoNombre = cargo.Nombre;
        DlgCobroSaldo = cargo.SaldoPendiente;
        DlgCobroMonto = cargo.SaldoPendiente;
        DlgCobroMotivo = string.Empty;
        _navigationStore.ShowModal(new SocioDialogViewModel(
            this, "Exonerar cargo", $"$ {cargo.SaldoPendiente:N2} pendientes · {cargo.Nombre}",
            "ExonerarCargo", ConfirmarExonerarCargoCommand, CancelarDialogoCommand, "Exonerar"));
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
            _navigationStore.ShowError("El monto a exonerar debe ser mayor a $ 0.00.");
            return;
        }

        if (DlgCobroMonto > DlgCobroSaldo)
        {
            _navigationStore.ShowError($"La exoneración no puede superar el saldo pendiente ($ {DlgCobroSaldo:N2}).");
            return;
        }

        if (string.IsNullOrWhiteSpace(DlgCobroMotivo))
        {
            _navigationStore.ShowError("La exoneración exige motivo (auditoría).");
            return;
        }

        var medio = MediosPagoCobro.FirstOrDefault(m => m.Id == DlgCobroMedioId);
        if (medio is null)
        {
            _navigationStore.ShowError("Seleccione la forma de pago asociada.");
            return;
        }

        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new ExonerarCargo(
                DlgCobroCargoId, DlgCobroMonto.Value, DlgCobroMotivo.Trim(), medio.Id, UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.ShowSuccess($"Cargo exonerado por $ {DlgCobroMonto:N2}.");
            await CargarCargosAsync(Detalle.Id, ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private void AbrirAnularCargo(Guid cargoClienteId)
    {
        var cargo = Cargos.FirstOrDefault(c => c.Id == cargoClienteId);
        if (cargo is null || cargo.Estado != "Pendiente")
        {
            _navigationStore.ShowError("El cargo no se puede anular.");
            return;
        }

        if (cargo.MontoPagado > 0 || cargo.MontoExonerado > 0)
        {
            _navigationStore.ShowError("El cargo tiene abonos; no se puede anular.");
            return;
        }

        DlgCobroCargoId = cargo.Id;
        DlgCobroCargoNombre = cargo.Nombre;
        DlgCobroSaldo = cargo.SaldoPendiente;
        DlgCobroMotivo = string.Empty;
        _navigationStore.ShowModal(new SocioDialogViewModel(
            this, "Anular cargo", cargo.Nombre,
            "AnularCargo", ConfirmarAnularCargoCommand, CancelarDialogoCommand, "Anular"));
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
            _navigationStore.ShowError("La anulación exige motivo.");
            return;
        }

        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new AnularCargo(
                DlgCobroCargoId, DlgCobroMotivo.Trim(), UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.ShowSuccess("Cargo anulado.");
            await CargarCargosAsync(Detalle.Id, ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    private async Task CargarMediosCobroAsync(CancellationToken ct)
    {
        try
        {
            var m = await _mediador.Send(new ListarMediosPago(SoloActivos: true), ct);
            if (m.EsExitoso)
            {
                MediosPagoCobro.Clear();
                foreach (var medio in m.Valor)
                {
                    MediosPagoCobro.Add(medio);
                }

                DlgCobroMedioId = MediosPagoCobro.FirstOrDefault(x => x.EsEfectivo)?.Id
                    ?? MediosPagoCobro.FirstOrDefault()?.Id ?? Guid.Empty;
            }

            var t = await _mediador.Send(new ListarTurnos(SoloAbiertos: true), ct);
            if (t.EsExitoso)
            {
                TurnoCobro = t.Valor.FirstOrDefault(x => x.Estado == "Abierto");
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore.ShowError(ex.Message);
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
        catch
        {
        }
    }
}
