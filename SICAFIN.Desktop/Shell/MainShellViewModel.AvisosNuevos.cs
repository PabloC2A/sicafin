using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Material.Icons;
using SICAFIN.Application.Notificaciones;
using SICAFIN.Desktop.Navigation.Models;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Presentation.Notificaciones;
using SICAFIN.Desktop.ViewModels.Notificaciones;

namespace SICAFIN.Desktop.Shell;

public sealed partial class MainShellViewModel
{
    private readonly HashSet<Guid> _avisosConocidos = [];
    private readonly HashSet<Guid> _avisosLeidosSesion = [];
    private bool _buzonInicializado;
    private int _consultaAvisosEnCurso;
    private IDisposable? _actualizacionAvisos;
    private CancellationTokenSource? _duracionAvisoNuevo;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarAvisoNuevo))]
    [NotifyPropertyChangedFor(nameof(TituloAvisoNuevo))]
    [NotifyPropertyChangedFor(nameof(MensajeAvisoNuevo))]
    [NotifyPropertyChangedFor(nameof(TipoAvisoNuevo))]
    [NotifyPropertyChangedFor(nameof(IconoAvisoNuevo))]
    private IReadOnlyList<NotificacionDto> _avisosNuevos = [];

    internal bool ToastAvisoEnUso { get; set; }
    public bool MostrarAvisoNuevo => AvisosNuevos.Count > 0 && !SesionBloqueada && !IsModalOpen &&
        !IsBusy && !HayNotificacionAbierta && !NotificacionesAbiertas && CurrentViewModel is not CentroNotificacionesViewModel;
    public TipoNotificacion TipoAvisoNuevo => AvisosNuevos.Any(n => PresentacionAviso.RequiereRevision(n.Tipo))
        ? TipoNotificacion.Advertencia : TipoNotificacion.Informacion;
    public MaterialIconKind IconoAvisoNuevo => TipoAvisoNuevo == TipoNotificacion.Advertencia
        ? MaterialIconKind.AlertCircleOutline : MaterialIconKind.BellOutline;
    public string TituloAvisoNuevo => (AvisosNuevos.Count, TipoAvisoNuevo) switch
    {
        (1, TipoNotificacion.Advertencia) => "Nuevo aviso para revisar",
        (1, _) => "Nuevo aviso informativo",
        (_, TipoNotificacion.Advertencia) => $"{AvisosNuevos.Count} avisos nuevos · Hay avisos para revisar",
        _ => $"{AvisosNuevos.Count} avisos informativos nuevos",
    };
    public string MensajeAvisoNuevo => AvisosNuevos.Count == 0
        ? string.Empty
        : "Consulta el detalle en el centro de notificaciones.";

    private void IniciarActualizacionAvisos()
    {
        _actualizacionAvisos?.Dispose();
        _actualizacionAvisos = AdaptadorUiAvalonia.IniciarTemporizador(
            TimeSpan.FromSeconds(60), AlActualizarAvisos);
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
        if (nuevos.Length == 0 || IsBusy || IsModalOpen || HayNotificacionAbierta || NotificacionesAbiertas ||
            CurrentViewModel is CentroNotificacionesViewModel) return;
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
            while (ToastAvisoEnUso) await Task.Delay(TimeSpan.FromSeconds(1), ct);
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
    private void VerAvisoNuevo()
    {
        if (!MostrarAvisoNuevo) return;
        MostrarCentroNotificaciones(AvisosNuevos.Count == 1 ? AvisosNuevos[0].Id : null);
    }

    private void DetenerActualizacionAvisos()
    {
        _actualizacionAvisos?.Dispose();
        _actualizacionAvisos = null;
        _duracionAvisoNuevo?.Cancel();
        _duracionAvisoNuevo?.Dispose();
        _duracionAvisoNuevo = null;
        AvisosNuevos = [];
    }
}
