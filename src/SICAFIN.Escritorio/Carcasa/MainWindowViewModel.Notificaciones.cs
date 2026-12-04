using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Material.Icons;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;

namespace SICAFIN.Escritorio;

public sealed partial class MainWindowViewModel
{
    internal TimeSpan DuracionNotificacion { get; set; } = TimeSpan.FromSeconds(3.5);

    /// <summary>Título visible de la notificación flotante.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayNotificacionAbierta))]
    public partial string TituloNotificacion { get; private set; } = string.Empty;

    /// <summary>Mensaje visible de la notificación flotante.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayNotificacionAbierta))]
    public partial string MensajeNotificacion { get; private set; } = string.Empty;

    /// <summary>Severidad visual activa de la notificación flotante.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IconoNotificacion))]
    public partial TipoNotificacion TipoNotificacionActual { get; private set; } = TipoNotificacion.Informacion;

    /// <summary>Indica si debe mostrarse la tarjeta flotante de notificación.</summary>
    public bool HayNotificacionAbierta => !string.IsNullOrWhiteSpace(MensajeNotificacion);

    /// <summary>Icono Material asociado a la severidad actual del aviso.</summary>
    public MaterialIconKind IconoNotificacion => TipoNotificacionActual switch
    {
        TipoNotificacion.Exito => MaterialIconKind.CheckCircleOutline,
        TipoNotificacion.Error => MaterialIconKind.AlertCircleOutline,
        TipoNotificacion.Informacion => MaterialIconKind.InformationOutline,
        _ => MaterialIconKind.AlertOutline,
    };

    /// <summary>Muestra una notificación flotante con cierre automático configurable.</summary>
    public void MostrarNotificacion(TipoNotificacion tipo, string mensaje, string? titulo = null)
    {
        if (Volatile.Read(ref _liberado) != 0 || string.IsNullOrWhiteSpace(mensaje))
        {
            return;
        }

        CancelarTemporizadorNotificacion();
        TipoNotificacionActual = tipo;
        TituloNotificacion = string.IsNullOrWhiteSpace(titulo)
            ? tipo switch
            {
                TipoNotificacion.Exito => "Operación exitosa",
                TipoNotificacion.Error => "No se pudo completar",
                TipoNotificacion.Advertencia => "Atención",
                _ => "Para su información",
            }
            : titulo.Trim();
        MensajeNotificacion = mensaje.Trim();
        IniciarCierreAutomaticoNotificacion();
    }

    /// <summary>Cierra y limpia inmediatamente la notificación flotante activa.</summary>
    public void LimpiarNotificacion()
    {
        CancelarTemporizadorNotificacion();
        TituloNotificacion = string.Empty;
        MensajeNotificacion = string.Empty;
    }

    [RelayCommand]
    private void CerrarNotificacion() => LimpiarNotificacion();

    private void AlCambiarPropiedadPantalla(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(PantallaEscrituraViewModel.Mensaje)
            || sender is not PantallaEscrituraViewModel pantalla)
        {
            return;
        }

        EjecutarEnHiloUi(() =>
        {
            if (Volatile.Read(ref _liberado) != 0
                || !ReferenceEquals(PantallaActiva, pantalla)
                || string.IsNullOrWhiteSpace(pantalla.Mensaje)
                || ModalAbiertoEnCarcasa())
            {
                return;
            }

            MostrarNotificacion(ClasificarMensaje(pantalla.Mensaje), pantalla.Mensaje);
        });
    }

    private bool ModalAbiertoEnCarcasa() =>
        UsuariosActiva is { MostrarModalNuevoUsuario: true } or { MostrarPanelRoles: true }
        || SuplenciaActiva is { MostrarCierre: true };

    internal static TipoNotificacion ClasificarMensaje(string mensaje)
    {
        if (mensaje.StartsWith("E-", StringComparison.OrdinalIgnoreCase)
            || mensaje.Contains("no se pudo", StringComparison.OrdinalIgnoreCase)
            || mensaje.Contains("no tiene", StringComparison.OrdinalIgnoreCase)
            || mensaje.Contains("ingrese", StringComparison.OrdinalIgnoreCase)
            || mensaje.Contains("seleccione", StringComparison.OrdinalIgnoreCase)
            || mensaje.Contains("rechaz", StringComparison.OrdinalIgnoreCase)
            || mensaje.Contains("inválid", StringComparison.OrdinalIgnoreCase)
            || mensaje.Contains("error", StringComparison.OrdinalIgnoreCase)
            || mensaje.Contains("no confirm", StringComparison.OrdinalIgnoreCase)
            || mensaje.Contains("no coincide", StringComparison.OrdinalIgnoreCase)
            || mensaje.Contains("no encontr", StringComparison.OrdinalIgnoreCase))
        {
            return TipoNotificacion.Error;
        }

        if (mensaje.Contains("pendiente", StringComparison.OrdinalIgnoreCase)
            || mensaje.Contains("otra operación", StringComparison.OrdinalIgnoreCase)
            || mensaje.Contains("revocad", StringComparison.OrdinalIgnoreCase))
        {
            return TipoNotificacion.Advertencia;
        }

        if (mensaje.Contains("creado", StringComparison.OrdinalIgnoreCase)
            || mensaje.Contains("registrad", StringComparison.OrdinalIgnoreCase)
            || mensaje.Contains("asignado", StringComparison.OrdinalIgnoreCase)
            || mensaje.Contains("retiro de rol", StringComparison.OrdinalIgnoreCase)
            || mensaje.Contains("actualizad", StringComparison.OrdinalIgnoreCase)
            || mensaje.Contains("guardad", StringComparison.OrdinalIgnoreCase)
            || mensaje.Contains("otorgad", StringComparison.OrdinalIgnoreCase)
            || mensaje.Contains("finalizada", StringComparison.OrdinalIgnoreCase)
            || mensaje.Contains("configurada", StringComparison.OrdinalIgnoreCase)
            || mensaje.Contains("estado:", StringComparison.OrdinalIgnoreCase))
        {
            return TipoNotificacion.Exito;
        }

        return TipoNotificacion.Informacion;
    }

    private void IniciarCierreAutomaticoNotificacion()
    {
        var cts = new CancellationTokenSource();
        _cierreNotificacionCts = cts;
        _ = CerrarNotificacionTrasEsperaAsync(cts.Token);
    }

    private async Task CerrarNotificacionTrasEsperaAsync(CancellationToken ct)
    {
        try
        {
            await Task.Delay(DuracionNotificacion, ct).ConfigureAwait(false);
            if (!ct.IsCancellationRequested && Volatile.Read(ref _liberado) == 0)
            {
                EjecutarEnHiloUi(() =>
                {
                    if (Volatile.Read(ref _liberado) == 0 && !ct.IsCancellationRequested)
                    {
                        LimpiarNotificacion();
                    }
                });
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private void CancelarTemporizadorNotificacion()
    {
        _cierreNotificacionCts?.Cancel();
        _cierreNotificacionCts?.Dispose();
        _cierreNotificacionCts = null;
    }
}
