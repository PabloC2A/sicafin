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
    partial void OnDlgCobroMedioIdChanged(Guid value)
    {
        if (MediosPagoCobro.FirstOrDefault(m => m.Id == value)?.EsEfectivo == true)
        {
            DlgCobroReferencia = null;
            DlgCobroBanco = null;
        }
        OnPropertyChanged(nameof(CobroRequiereBancoYReferencia));
    }
    partial void OnTurnoCobroChanged(TurnoCajaDto? value) => OnPropertyChanged(nameof(TurnoCobroTexto));

    // ── Aplicar cargo ────────────────────────────────────────
    [RelayCommand]
    private async Task AbrirAplicarCargoAsync(CancellationToken ct)
    {
        if (!PuedeEditarDatos)
        {
            return;
        }

        var vigente = CapturarContextoFicha();
        if (!await CargarCatalogoCargosAsync(ct) || !vigente()) return;
        DlgCargoId = Guid.Empty;
        DlgCargoVencimiento = null;
        _dialogos.MostrarDialogoSocio(
            this, "Aplicar cargo", "Cargo al socio. El cobro se realiza en Ventanilla.",
            ModoDialogoSocio.Cargo, ConfirmarAplicarCargoCommand, CancelarDialogoCommand);
    }

    [RelayCommand]
    private async Task ConfirmarAplicarCargoAsync(CancellationToken ct)
    {
        if (!PuedeEditarDatos || Detalle is not { } detalle)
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
            var r = await EnviarAsync(new AplicarCargo(
                detalle.Id, DlgCargoId, UsuarioActual(), DlgCargoVencimiento), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.MostrarExito("Cargo aplicado correctamente.");
            await CargarCargosAsync(detalle.Id, ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    // ── Cobro / exoneración / anulación de cargos ────────────
    [RelayCommand]
    private async Task AbrirCobroCargoAsync(Guid cargoId, CancellationToken ct)
    {
        if (!PuedeCobrarCargo)
        {
            return;
        }

        var cargo = Cargos.FirstOrDefault(c => c.Id == cargoId);
        if (cargo is null || !cargo.AdmiteAbonos)
        {
            _navigationStore.MostrarError("El cargo no admite cobros.");
            return;
        }

        if (!await CargarMediosCobroAsync(ct)) return;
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
        if (!PuedeCobrarCargo || Detalle is not { } detalle)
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

        if (medio.EsEfectivo && !await ActualizarTurnoCobroAsync(ct)) return;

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
            var r = await EnviarAsync(new PagarCargo(
                DlgCobroCargoId, DlgCobroMonto.Value, medio.Id, UsuarioActual(),
                TurnoCaja.TurnoIdParaEfectivo(TurnoCobro, medio.EsEfectivo),
                medio.EsEfectivo || string.IsNullOrWhiteSpace(DlgCobroReferencia) ? null : DlgCobroReferencia.Trim(),
                medio.EsEfectivo || string.IsNullOrWhiteSpace(DlgCobroBanco) ? null : DlgCobroBanco.Trim()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.MostrarExito($"Cargo cobrado por $ {DlgCobroMonto:N2}.");
            await CargarCargosAsync(detalle.Id, ct);
            await ActualizarTurnoCobroAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private async Task AbrirExonerarCargoAsync(Guid cargoId, CancellationToken ct)
    {
        if (!PuedeGestionarEstadoCargo)
        {
            return;
        }

        var cargo = Cargos.FirstOrDefault(c => c.Id == cargoId);
        if (cargo is null || !cargo.AdmiteAbonos)
        {
            _navigationStore.MostrarError("El cargo no admite exoneración.");
            return;
        }

        if (!await CargarMediosCobroAsync(ct, consultarTurno: false)) return;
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
        if (!PuedeGestionarEstadoCargo || Detalle is not { } detalle)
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
            var r = await EnviarAsync(new ExonerarCargo(
                DlgCobroCargoId, DlgCobroMonto.Value, DlgCobroMotivo.Trim(), medio.Id, UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.MostrarExito($"Cargo exonerado por $ {DlgCobroMonto:N2}.");
            await CargarCargosAsync(detalle.Id, ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private void AbrirAnularCargo(Guid cargoId)
    {
        if (!PuedeGestionarEstadoCargo)
        {
            return;
        }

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
        if (!PuedeGestionarEstadoCargo || Detalle is not { } detalle)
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
            var r = await EnviarAsync(new AnularCargo(
                DlgCobroCargoId, DlgCobroMotivo.Trim(), UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.MostrarExito("Cargo anulado.");
            await CargarCargosAsync(detalle.Id, ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    private async Task<bool> CargarMediosCobroAsync(CancellationToken ct, bool consultarTurno = true)
    {
        MediosPagoCobro.Clear();
        DlgCobroMedioId = Guid.Empty;
        TurnoCobro = null;
        try
        {
            var medios = await EnviarAsync(new ListarMediosPago(SoloActivos: true), ct);
            if (medios.EsExitoso)
            {
                foreach (var medio in medios.Valor) MediosPagoCobro.Add(medio);
                DlgCobroMedioId = TurnoCaja.IdEfectivoPorDefecto(MediosPagoCobro);
            }
            else
            {
                _navigationStore.MostrarError("No se pudieron consultar las formas de cobro. Vuelva a abrir el cobro para reintentar.");
                return false;
            }
            return !consultarTurno || await ActualizarTurnoCobroAsync(ct);
        }
        catch (OperationCanceledException) { return false; }
        catch (Exception ex)
        {
            _navigationStore.MostrarErrorInesperado(ex, "No se pudieron cargar las formas de cobro");
            return false;
        }
    }

    private async Task<bool> ActualizarTurnoCobroAsync(CancellationToken ct)
    {
        TurnoCobro = null;
        try
        {
            var resultado = await EnviarAsync(new ObtenerTurnoDelOperador(), ct);
            if (!resultado.EsExitoso)
            {
                _navigationStore.MostrarErrores(resultado.Errores);
                return false;
            }
            TurnoCobro = resultado.Valor;
            return true;
        }
        catch (OperationCanceledException) { return false; }
        catch (Exception ex)
        {
            _navigationStore.MostrarErrorInesperado(ex, "No se pudo consultar el turno de cobro");
            return false;
        }
    }

    private async Task<bool> CargarCatalogoCargosAsync(CancellationToken ct)
    {
        if (CargosCatalogo.Count > 0)
        {
            return true;
        }

        try
        {
            var r = await EnviarAsync(new ListarCargos(SoloActivos: true), ct);
            if (r.EsExitoso)
            {
                CargosCatalogo.Clear();
                foreach (var c in r.Valor)
                {
                    CargosCatalogo.Add(c);
                }
            }
            if (!r.EsExitoso) _navigationStore.MostrarErrores(r.Errores);
            return r.EsExitoso;
        }
        catch (OperationCanceledException) { return false; }
        catch (Exception ex)
        {
            _navigationStore.MostrarErrorInesperado(ex, "No se pudo cargar el catálogo de cargos");
            return false;
        }
    }
}
