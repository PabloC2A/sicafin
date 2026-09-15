using System;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Creditos.Comandos;

namespace SICAFIN.Desktop.ViewModels.Creditos;

public sealed partial class CreditosViewModel
{
    // --- Modo 3: Aprobación, Rechazo y Desembolso ---
    [ObservableProperty]
    private string _motivoRechazo = string.Empty;

    public async Task CargarBandejaAprobacionAsync(CancellationToken ct)
    {
        await Task.CompletedTask;
    }

    [RelayCommand]
    private async Task AprobarCreditoActualAsync(CancellationToken ct)
    {
        if (Credito is null)
        {
            _navigationStore?.ShowError("Seleccione un crédito para aprobar.");
            return;
        }

        if (Credito.Estado != "Solicitado")
        {
            _navigationStore?.ShowError($"El crédito se encuentra en estado '{Credito.Estado}'. Solo se aprueban operaciones en estado 'Solicitado'.");
            return;
        }

        try
        {
            Ocupado = true;
            MensajeCarga = "Aprobando operación y generando tabla francesa...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";

            var r = await _mediador.Send(new AprobarCredito(Credito.Id, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Operación {Credito.NumeroCredito} aprobada con éxito. Tabla de amortización generada.", "Crédito Aprobado");
            await CargarDatosCompletosCreditoAsync(Credito.Id, ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError($"Error al aprobar crédito: {ex.Message}");
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task RechazarCreditoActualAsync(CancellationToken ct)
    {
        if (Credito is null)
        {
            _navigationStore?.ShowError("Seleccione un crédito para rechazar.");
            return;
        }

        if (Credito.Estado != "Solicitado")
        {
            _navigationStore?.ShowError($"El crédito se encuentra en estado '{Credito.Estado}'. Solo se rechazan operaciones en estado 'Solicitado'.");
            return;
        }

        if (string.IsNullOrWhiteSpace(MotivoRechazo))
        {
            _navigationStore?.ShowError("Debe justificar el motivo del rechazo del crédito.");
            return;
        }

        try
        {
            Ocupado = true;
            MensajeCarga = "Registrando rechazo de la solicitud...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";

            var r = await _mediador.Send(new RechazarCredito(Credito.Id, MotivoRechazo.Trim(), usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Solicitud {Credito.NumeroCredito} rechazada.");
            MotivoRechazo = string.Empty;
            await CargarDatosCompletosCreditoAsync(Credito.Id, ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError($"Error al rechazar crédito: {ex.Message}");
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task DesembolsarCreditoActualAsync(CancellationToken ct)
    {
        if (Credito is null)
        {
            _navigationStore?.ShowError("Seleccione un crédito para desembolsar.");
            return;
        }

        if (Credito.Estado != "Aprobado")
        {
            _navigationStore?.ShowError($"El crédito se encuentra en estado '{Credito.Estado}'. Solo se desembolsan créditos previamente aprobados.");
            return;
        }

        await CargarMediosYTurnosAsync(ct);
        var medio = MedioPagoCobro ?? MediosPagoCredito.FirstOrDefault(m => m.EsEfectivo) ?? MediosPagoCredito.FirstOrDefault();
        if (medio is null)
        {
            _navigationStore?.ShowError("No hay medios de pago disponibles para el desembolso.");
            return;
        }

        if (medio.EsEfectivo && TurnoActivoCobro is null)
        {
            _navigationStore?.ShowError("Para desembolsar efectivo en ventanilla se requiere un turno de caja abierto.");
            return;
        }

        try
        {
            Ocupado = true;
            MensajeCarga = "Desembolsando fondos y activando cartera...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var turnoId = medio.EsEfectivo ? TurnoActivoCobro?.Id : null;

            var r = await _mediador.Send(new DesembolsarCredito(Credito.Id, medio.Id, usuarioId, turnoId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"¡Crédito {Credito.NumeroCredito} desembolsado por $ {Credito.MontoAprobado:N2}! Ya se encuentra activo para cobro de cuotas.", "Desembolso Exitoso");
            await CargarDatosCompletosCreditoAsync(Credito.Id, ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError($"Error al desembolsar: {ex.Message}");
        }
        finally
        {
            Ocupado = false;
        }
    }
}
