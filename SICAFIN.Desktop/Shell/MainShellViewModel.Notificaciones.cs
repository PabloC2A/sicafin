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
            await _mediator.Send(
                new SICAFIN.Application.Notificaciones.MarcarNotificacionLeida(aviso.Id, _sesion.UsuarioId),
                ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            // Avisos best-effort: se registra el fallo sin interrumpir al operador.
            navigationStore.RegistrarErrorInesperado(ex, "Buzón de notificaciones (marcar leída)");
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
            foreach (var n in Notificaciones.ToList())
            {
                await _mediator.Send(
                    new SICAFIN.Application.Notificaciones.MarcarNotificacionLeida(n.Id, _sesion.UsuarioId),
                    ct);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            // Avisos best-effort: se registra el fallo sin interrumpir al operador.
            navigationStore.RegistrarErrorInesperado(ex, "Buzón de notificaciones (marcar leídas)");
        }
        finally
        {
            Notificaciones.Clear();
            UnreadCount = 0;
        }
    }

    /// <summary>
    /// Buzón de avisos (mora y sistema): carga los pendientes de la sucursal
    /// matriz al iniciar el shell. Sin pendientes, la campanita queda vacía.
    /// Nunca lanza: los fallos se registran y la cancelación (fin de sesión) se ignora.
    /// </summary>
    private async Task CargarNotificacionesAsync(CancellationToken ct)
    {
        try
        {
            var sucs = await _mediator.Send(new SICAFIN.Application.Clientes.Consultas.ListarSucursales(), ct);
            var matriz = sucs.EsExitoso
                ? sucs.Valor.FirstOrDefault(s => s.EsMatriz)?.Id
                    ?? (sucs.Valor.Count > 0 ? sucs.Valor[0].Id : null)
                : null;
            if (matriz is null)
                return;

            var pendientes = await _mediator.Send(
                new SICAFIN.Application.Notificaciones.ListarPendientes(matriz.Value), ct);
            if (!pendientes.EsExitoso)
                return;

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
        }
    }
}
