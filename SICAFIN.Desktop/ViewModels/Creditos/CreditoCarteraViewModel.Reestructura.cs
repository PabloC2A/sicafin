using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Desktop.ViewModels.Creditos;

/// <summary>
/// Reestructuración con principio de cuatro ojos: solicitud, aprobación,
/// rechazo y aplicación (recalcula la tabla de amortización sobre el saldo).
/// </summary>
public sealed partial class CreditoCarteraViewModel
{
    [ObservableProperty]
    private int _mesesExtra = 3;

    [ObservableProperty]
    private int _mesesGracia;

    [ObservableProperty]
    private string _motivoReestructura = string.Empty;

    [ObservableProperty]
    private string _motivoRechazo = string.Empty;

    public ObservableCollection<SolicitudReestructuraDto> Solicitudes { get; } = [];

    [RelayCommand]
    private async Task SolicitarReestructuraAsync(CancellationToken ct)
    {
        if (Credito is null)
        {
            _navigationStore.ShowError("Consulte un crédito activo primero.");
            return;
        }

        if (Credito.Estado != "Activo")
        {
            _navigationStore.ShowError($"El crédito está en estado '{Credito.Estado}'. Solo se reestructuran créditos activos con saldo.");
            return;
        }

        if (string.IsNullOrWhiteSpace(MotivoReestructura))
        {
            _navigationStore.ShowError("Debe ingresar la justificación técnica de la reestructuración.");
            return;
        }

        try
        {
            Ocupado = true;
            BusyMessage = "Enviando solicitud de reestructura a gerencia...";
            var usuarioId = UsuarioActual();
            var r = await _mediador.Send(new SolicitarReestructura(
                Credito.Id, TipoReestructura.ExtensionPlazo, MesesExtra, MesesGracia,
                null, MotivoReestructura.Trim(), usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore.ShowSuccess("Solicitud de reestructuración registrada y enviada a revisión (principio de cuatro ojos).");
            MotivoReestructura = string.Empty;
            await CargarSolicitudesAsync(ct);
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
    private async Task AprobarSolicitudAsync(Guid solicitudId)
    {
        try
        {
            Ocupado = true;
            BusyMessage = "Aprobando solicitud de reestructura...";
            var usuarioId = UsuarioActual();
            var r = await _mediador.Send(new AprobarReestructura(solicitudId, usuarioId), CancellationToken.None);
            if (!r.EsExitoso)
            {
                _navigationStore.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore.ShowSuccess("Solicitud aprobada. Ahora puede presionar 'Aplicar' para recalcular las cuotas sobre el saldo.");
            await CargarSolicitudesAsync(CancellationToken.None);
        }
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
    private async Task RechazarSolicitudAsync(Guid solicitudId)
    {
        if (string.IsNullOrWhiteSpace(MotivoRechazo))
        {
            _navigationStore.ShowError("Escriba el motivo del rechazo antes de rechazar la solicitud.");
            return;
        }

        var motivo = MotivoRechazo.Trim();
        _navigationStore.ShowConfirmation(
            title: "Rechazar reestructura",
            message: "¿Confirma rechazar la solicitud de reestructuración? Esta decisión es definitiva.",
            confirmText: "Rechazar",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarRechazoAsync(solicitudId, motivo, token)),
            isDanger: true,
            details:
            [
                ("Motivo:", motivo),
            ]);
        await Task.CompletedTask;
    }

    private async Task EjecutarRechazoAsync(Guid solicitudId, string motivo, CancellationToken ct)
    {
        _navigationStore.CloseModal();

        try
        {
            Ocupado = true;
            BusyMessage = "Rechazando solicitud de reestructura...";
            var usuarioId = UsuarioActual();
            var r = await _mediador.Send(new RechazarReestructura(solicitudId, motivo, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore.ShowSuccess("Solicitud de reestructuración rechazada.");
            MotivoRechazo = string.Empty;
            await CargarSolicitudesAsync(ct);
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
    private async Task AplicarSolicitudAsync(Guid solicitudId)
    {
        try
        {
            Ocupado = true;
            BusyMessage = "Regenerando tabla de amortización sobre el saldo de capital...";
            var usuarioId = UsuarioActual();
            var r = await _mediador.Send(new AplicarReestructura(solicitudId, usuarioId), CancellationToken.None);
            if (!r.EsExitoso)
            {
                _navigationStore.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore.ShowSuccess("¡Reestructuración aplicada exitosamente! Se generaron las nuevas cuotas y se preservó el histórico.");
            if (Credito != null)
            {
                var recarga = await _mediador.Send(new ObtenerCredito(Credito.Id), CancellationToken.None);
                if (recarga.EsExitoso)
                {
                    Credito = recarga.Valor;
                }
            }

            await CargarSolicitudesAsync(CancellationToken.None);
            await CargarGestionAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            _navigationStore.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    private async Task CargarSolicitudesAsync(CancellationToken ct)
    {
        Solicitudes.Clear();
        if (Credito is null)
        {
            return;
        }

        var s = await _mediador.Send(new ListarSolicitudesReestructura(Credito.Id), ct);
        if (s.EsExitoso)
        {
            foreach (var sol in s.Valor)
            {
                Solicitudes.Add(sol);
            }
        }
    }
}
