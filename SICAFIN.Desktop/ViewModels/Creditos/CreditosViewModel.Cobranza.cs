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
using SICAFIN.Application.Creditos.Comandos;

namespace SICAFIN.Desktop.ViewModels.Creditos;

public sealed partial class CreditosViewModel
{
    // --- Modo 2: Cobro de Cuotas en Ventanilla y Reversión ---
    [ObservableProperty]
    private decimal _montoCobro;

    [ObservableProperty]
    private MedioPagoDto? _medioPagoCobro;

    [ObservableProperty]
    private TurnoCajaDto? _turnoActivoCobro;

    [ObservableProperty]
    private string? _referenciaCobro;

    [ObservableProperty]
    private string? _bancoCobro;

    [ObservableProperty]
    private bool _permitirExcedente;

    [ObservableProperty]
    private string _motivoReversion = string.Empty;

    public ObservableCollection<MedioPagoDto> MediosPagoCredito { get; } = [];

    public bool RequiereBancoYReferenciaCobro => MedioPagoCobro != null && !MedioPagoCobro.EsEfectivo;

    partial void OnMedioPagoCobroChanged(MedioPagoDto? value)
    {
        OnPropertyChanged(nameof(RequiereBancoYReferenciaCobro));
    }

    public async Task CargarMediosYTurnosAsync(CancellationToken ct)
    {
        try
        {
            if (MediosPagoCredito.Count == 0)
            {
                var m = await _mediador.Send(new ListarMediosPago(SoloActivos: true), ct);
                if (m.EsExitoso)
                {
                    MediosPagoCredito.Clear();
                    foreach (var medio in m.Valor) MediosPagoCredito.Add(medio);
                    MedioPagoCobro = MediosPagoCredito.FirstOrDefault(x => x.EsEfectivo) ?? MediosPagoCredito.FirstOrDefault();
                }
            }

            var t = await _mediador.Send(new ListarTurnos(SoloAbiertos: true), ct);
            if (t.EsExitoso)
            {
                TurnoActivoCobro = t.Valor.FirstOrDefault(x => x.Estado == "Abierto");
            }
        }
        catch { }
    }

    public async Task PrepararCobranzaAsync(CancellationToken ct)
    {
        await CargarMediosYTurnosAsync(ct);
        if (Credito != null)
        {
            var primera = Credito.Cuotas.FirstOrDefault(c => c.Estado == "Pendiente");
            if (primera != null)
            {
                MontoCobro = primera.Total;
            }
        }
    }

    [RelayCommand]
    private void EjecutarCobroCuota()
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

        if (MontoCobro <= 0)
        {
            _navigationStore?.ShowError("El monto a pagar debe ser mayor a $ 0.00.");
            return;
        }

        if (MedioPagoCobro is null)
        {
            _navigationStore?.ShowError("Seleccione la forma de pago.");
            return;
        }

        if (MedioPagoCobro.EsEfectivo && TurnoActivoCobro is null)
        {
            _navigationStore?.ShowError("Regla de Caja: El pago en efectivo exige un turno de caja abierto.");
            return;
        }

        if (!MedioPagoCobro.EsEfectivo && string.IsNullOrWhiteSpace(ReferenciaCobro))
        {
            _navigationStore?.ShowError("Para pagos no en efectivo debe ingresar el número de referencia / comprobante.");
            return;
        }

        _navigationStore?.ShowConfirmation(
            title: "Confirmar Cobro de Cuota",
            message: $"¿Desea asentar el cobro de $ {MontoCobro:N2} para la operación {Credito.NumeroCredito}?",
            confirmText: "Cobrar Cuota",
            confirmCommand: new AsyncRelayCommand(ConfirmarCobroCuotaAsync),
            isDanger: false,
            details:
            [
                ("Operación:", Credito.NumeroCredito),
                ("Socio:", ClienteTitular?.NombreCompleto ?? "-"),
                ("Monto:", $"$ {MontoCobro:N2}"),
                ("Forma de Pago:", MedioPagoCobro.Nombre),
                ("Turno de Caja:", TurnoActivoCobro != null ? "Abierto" : "N/A")
            ]);
    }

    private async Task ConfirmarCobroCuotaAsync()
    {
        _navigationStore?.CloseModal();
        if (Credito is null || MedioPagoCobro is null) return;

        try
        {
            Ocupado = true;
            MensajeCarga = "Procesando pago y asiento contable de cartera...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var turnoId = MedioPagoCobro.EsEfectivo ? TurnoActivoCobro?.Id : null;

            var r = await _mediador.Send(new PagarCuota(
                Credito.Id,
                MontoCobro,
                MedioPagoCobro.Id,
                usuarioId,
                turnoId,
                ReferenciaCobro,
                BancoCobro,
                PermitirExcedente), CancellationToken.None);

            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Pago de $ {MontoCobro:N2} acreditado y contabilizado exitosamente.");
            ReferenciaCobro = null;
            BancoCobro = null;

            await CargarDatosCompletosCreditoAsync(Credito.Id, CancellationToken.None);
            ActivarModo(0);
        }
        catch (Exception ex)
        {
            _navigationStore?.ShowError($"Error en cobro de cuota: {ex.Message}");
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private void ReversarUltimoPago()
    {
        if (Credito is null)
        {
            _navigationStore?.ShowError("Consulte un crédito primero.");
            return;
        }

        if (TurnoActivoCobro is null)
        {
            _navigationStore?.ShowError("Se requiere un turno de caja abierto para registrar la reversión del pago.");
            return;
        }

        if (string.IsNullOrWhiteSpace(MotivoReversion))
        {
            _navigationStore?.ShowError("Debe especificar el motivo formal de la reversión.");
            return;
        }

        _navigationStore?.ShowConfirmation(
            title: "Reversión de Pago de Crédito",
            message: $"¿Confirma la anulación del último pago realizado en el crédito {Credito.NumeroCredito}? Se reabrirán las cuotas y se creará el asiento espejo.",
            confirmText: "Reversar Pago",
            confirmCommand: new AsyncRelayCommand(ConfirmarReversionPagoAsync),
            isDanger: true,
            details:
            [
                ("Operación:", Credito.NumeroCredito),
                ("Motivo:", MotivoReversion.Trim()),
                ("Usuario:", _sesion?.UsuarioId ?? "admin")
            ]);
    }

    private async Task ConfirmarReversionPagoAsync()
    {
        _navigationStore?.CloseModal();
        if (Credito is null || TurnoActivoCobro is null) return;

        try
        {
            Ocupado = true;
            MensajeCarga = "Reversando pago y reabriendo cuotas...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";

            var r = await _mediador.Send(new ReversarPagoCredito(
                Credito.Id,
                MotivoReversion.Trim(),
                usuarioId,
                TurnoActivoCobro.Id), CancellationToken.None);

            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess("¡Último pago reversado exitosamente! Las cuotas fueron restauradas.");
            MotivoReversion = string.Empty;
            await CargarDatosCompletosCreditoAsync(Credito.Id, CancellationToken.None);
            ActivarModo(0);
        }
        catch (Exception ex)
        {
            _navigationStore?.ShowError($"Error al reversar pago: {ex.Message}");
        }
        finally
        {
            Ocupado = false;
        }
    }
}
