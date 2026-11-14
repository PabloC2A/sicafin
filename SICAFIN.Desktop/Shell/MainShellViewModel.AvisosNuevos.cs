using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Notificaciones;

namespace SICAFIN.Desktop.Shell;

public sealed partial class MainShellViewModel
{
    private readonly HashSet<Guid> _avisosConocidos = [];
    private readonly HashSet<Guid> _avisosLeidosSesion = [];
    private bool _buzonInicializado;
    private int _consultaAvisosEnCurso;
    private DispatcherTimer? _actualizacionAvisos;
    private CancellationTokenSource? _duracionAvisoNuevo;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarAvisoNuevo))]
    [NotifyPropertyChangedFor(nameof(TituloAvisoNuevo))]
    [NotifyPropertyChangedFor(nameof(MensajeAvisoNuevo))]
    [NotifyPropertyChangedFor(nameof(AccionAvisoNuevo))]
    private IReadOnlyList<NotificacionDto> _avisosNuevos = [];

    public bool MostrarAvisoNuevo => AvisosNuevos.Count > 0 && !IsModalOpen && !IsBusy && !HayNotificacionAbierta && !NotificacionesAbiertas;
    public string TituloAvisoNuevo => AvisosNuevos.Count == 1 ? "Nuevo aviso" : $"{AvisosNuevos.Count} avisos nuevos";
    public string MensajeAvisoNuevo => AvisosNuevos.Count == 1 ? AvisosNuevos[0].Mensaje : "Hay nuevos pendientes en el buzón de notificaciones.";
    public string AccionAvisoNuevo => AvisosNuevos.Count == 1 && TieneDestino(AvisosNuevos[0]) ? "Ver operación →" : "Ver avisos →";

    private static bool TieneDestino(NotificacionDto aviso) => aviso.ReferenciaId is { } id && id != Guid.Empty
        && aviso.Tipo is "CreditoPorAprobar" or "CuotaVencida" or "TurnoSinCerrar" or "ProvisionGenerada";

    private void IniciarActualizacionAvisos()
    {
        // DispatcherTimer conserva todas las actualizaciones de la colección en el hilo de UI.
        if (Avalonia.Application.Current is null) return;
        _actualizacionAvisos = new DispatcherTimer { Interval = TimeSpan.FromSeconds(60) };
        _actualizacionAvisos.Tick += AlActualizarAvisos;
        _actualizacionAvisos.Start();
    }

    private void AlActualizarAvisos(object? sender, EventArgs e)
    {
        if (!_disposed && !NotificacionesOcupadas && !IsBusy)
            _ = CargarNotificacionesAsync(_vidaSesion.Token);
    }

    partial void OnNotificacionesAbiertasChanged(bool value)
    {
        OnPropertyChanged(nameof(MostrarAvisoNuevo));
        if (value && !_disposed && !NotificacionesOcupadas)
            _ = CargarNotificacionesAsync(_vidaSesion.Token);
    }

    private void MostrarNuevosAvisos(NotificacionDto[] nuevos)
    {
        // El contador conserva todos los avisos; la tarjeta nunca interrumpe una operación o diálogo.
        if (nuevos.Length == 0 || IsBusy || IsModalOpen || HayNotificacionAbierta || NotificacionesAbiertas) return;
        _duracionAvisoNuevo?.Cancel();
        _duracionAvisoNuevo?.Dispose();
        _duracionAvisoNuevo = CancellationTokenSource.CreateLinkedTokenSource(_vidaSesion.Token);
        AvisosNuevos = nuevos;
        _ = OcultarAvisoNuevoAsync(_duracionAvisoNuevo.Token);
    }

    private async Task OcultarAvisoNuevoAsync(CancellationToken ct)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(10), ct);
            ct.ThrowIfCancellationRequested();
            if (!_disposed) AvisosNuevos = [];
        }
        catch (OperationCanceledException) { }
    }

    [RelayCommand]
    private void CerrarAvisoNuevo()
    {
        _duracionAvisoNuevo?.Cancel();
        AvisosNuevos = [];
    }

    [RelayCommand]
    private async Task VerAvisoNuevoAsync(CancellationToken ct)
    {
        var nuevos = AvisosNuevos;
        CerrarAvisoNuevo();
        if (_disposed || nuevos.Count == 0) return;
        if (nuevos.Count == 1 && TieneDestino(nuevos[0])) await AbrirNotificacionAsync(nuevos[0], ct);
        else NotificacionesAbiertas = true;
    }

    private void DetenerActualizacionAvisos()
    {
        if (_actualizacionAvisos is not null)
        {
            _actualizacionAvisos.Stop();
            _actualizacionAvisos.Tick -= AlActualizarAvisos;
            _actualizacionAvisos = null;
        }
        _duracionAvisoNuevo?.Cancel();
        _duracionAvisoNuevo?.Dispose();
        _duracionAvisoNuevo = null;
        AvisosNuevos = [];
    }
}
