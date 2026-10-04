using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace SICAFIN.Desktop.Shell;

/// <summary>
/// Buzón de avisos (mora y sistema) de la topbar: carga los pendientes de la
/// sucursal matriz al iniciar el shell y permite marcarlos como leídos.
/// </summary>
public sealed partial class MainShellViewModel
{
    public ObservableCollection<SICAFIN.Application.Notificaciones.NotificacionDto> Notificaciones { get; } = new();

    [ObservableProperty]
    private int _unreadCount;

    [ObservableProperty]
    private bool _cargandoNotificaciones;

    [ObservableProperty]
    private string _errorNotificaciones = string.Empty;

    [RelayCommand]
    private async Task ActualizarNotificacionesAsync(CancellationToken ct)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _vidaSesion.Token);
        await CargarNotificacionesAsync(linked.Token);
    }

    [RelayCommand]
    private void CloseNotification()
    {
        navigationStore.ClearNotification();
    }

    [RelayCommand]
    private async Task MarkOneReadAsync(SICAFIN.Application.Notificaciones.NotificacionDto aviso, CancellationToken ct)
    {
        if (aviso is null)
        {
            return;
        }

        try
        {
            var resultado = await _mediator.Send(
                new SICAFIN.Application.Notificaciones.MarcarNotificacionLeida(aviso.Id, _sesion.UsuarioId), ct);
            if (!resultado.EsExitoso)
            {
                navigationStore.ShowWarning("No se pudo marcar el aviso como leído. Intente de nuevo.");
                return;
            }
        }
        catch (OperationCanceledException) { return; }
        catch (Exception ex)
        {
            // Avisos best-effort: se registra el fallo sin interrumpir al operador.
            navigationStore.RegistrarErrorInesperado(ex, "Buzón de notificaciones (marcar leída)");
            navigationStore.ShowWarning("No se pudo marcar el aviso como leído. Intente de nuevo.");
            return;
        }

        Notificaciones.Remove(aviso);
        UnreadCount = Notificaciones.Count;
    }

    [RelayCommand]
    private async Task MarkAllReadAsync(CancellationToken ct)
    {
        try
        {
            foreach (var aviso in Notificaciones.ToList())
            {
                ct.ThrowIfCancellationRequested();
                var resultado = await _mediator.Send(
                    new SICAFIN.Application.Notificaciones.MarcarNotificacionLeida(aviso.Id, _sesion.UsuarioId), ct);
                if (!resultado.EsExitoso)
                {
                    navigationStore.ShowWarning("Algunos avisos siguen pendientes. Intente marcarlos de nuevo.");
                    return;
                }
                Notificaciones.Remove(aviso);
                UnreadCount = Notificaciones.Count;
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            navigationStore.RegistrarErrorInesperado(ex, "Buzón de notificaciones (marcar leídas)");
            navigationStore.ShowWarning("Algunos avisos siguen pendientes. Intente marcarlos de nuevo.");
        }
    }

    /// <summary>
    /// Buzón de avisos (mora y sistema): carga los pendientes de la sucursal
    /// matriz al iniciar el shell. Sin pendientes, la campanita queda vacía.
    /// Nunca lanza: los fallos se registran y la cancelación (fin de sesión) se ignora.
    /// </summary>
    private async Task CargarNotificacionesAsync(CancellationToken ct)
    {
        CargandoNotificaciones = true;
        ErrorNotificaciones = string.Empty;
        try
        {
            var sucs = await _mediator.Send(new SICAFIN.Application.Clientes.Consultas.ListarSucursales(), ct);
            var matriz = sucs.EsExitoso
                ? sucs.Valor.FirstOrDefault(s => s.EsMatriz)?.Id
                    ?? (sucs.Valor.Count > 0 ? sucs.Valor[0].Id : null)
                : null;
            if (matriz is null)
            {
                ErrorNotificaciones = "No se pudieron consultar los avisos de la sucursal. Intente actualizar.";
                return;
            }

            var pendientes = await _mediator.Send(
                new SICAFIN.Application.Notificaciones.ListarPendientes(matriz.Value), ct);
            if (!pendientes.EsExitoso)
            {
                ErrorNotificaciones = "No se pudieron consultar los avisos. Intente actualizar.";
                return;
            }

            Notificaciones.Clear();
            foreach (var n in pendientes.Valor)
                Notificaciones.Add(n);
            UnreadCount = Notificaciones.Count;
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            // Avisos best-effort: se registra el fallo sin interrumpir al operador.
            navigationStore.RegistrarErrorInesperado(ex, "Buzón de notificaciones (carga)");
            ErrorNotificaciones = "No se pudieron consultar los avisos. Intente actualizar.";
        }
        finally { CargandoNotificaciones = false; }
    }
}
