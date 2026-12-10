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
    [NotifyPropertyChangedFor(
        nameof(IconoNotificacion),
        nameof(EsNotificacionExito),
        nameof(EsNotificacionError),
        nameof(EsNotificacionAdvertencia),
        nameof(EsNotificacionInformacion))]
    public partial TipoNotificacion TipoNotificacionActual { get; private set; } = TipoNotificacion.Informacion;

    /// <summary>Indica si la notificación activa es de éxito.</summary>
    public bool EsNotificacionExito => TipoNotificacionActual == TipoNotificacion.Exito;

    /// <summary>Indica si la notificación activa es de error.</summary>
    public bool EsNotificacionError => TipoNotificacionActual == TipoNotificacion.Error;

    /// <summary>Indica si la notificación activa es de advertencia.</summary>
    public bool EsNotificacionAdvertencia => TipoNotificacionActual == TipoNotificacion.Advertencia;

    /// <summary>Indica si la notificación activa es informativa.</summary>
    public bool EsNotificacionInformacion => TipoNotificacionActual == TipoNotificacion.Informacion;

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

        EjecutarEnHiloUi(() =>
        {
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
            if (tipo != TipoNotificacion.Error)
            {
                IniciarCierreAutomaticoNotificacion();
            }
        });
    }

    /// <summary>Cierra y limpia inmediatamente la notificación flotante activa.</summary>
    public void LimpiarNotificacion() =>
        EjecutarEnHiloUi(() =>
        {
            CancelarTemporizadorNotificacion();
            TituloNotificacion = string.Empty;
            MensajeNotificacion = string.Empty;
        });

    [RelayCommand]
    private void CerrarNotificacion() => LimpiarNotificacion();

    private void AlEmitirAvisoPantalla(PantallaEscrituraViewModel pantalla, AvisoPantalla aviso)
    {
        EjecutarEnHiloUi(() =>
        {
            if (Volatile.Read(ref _liberado) != 0
                || !ReferenceEquals(PantallaActiva, pantalla)
                || ModalAbiertoEnCarcasa())
            {
                return;
            }

            var mensaje = string.IsNullOrWhiteSpace(aviso.Codigo) ? aviso.Mensaje : $"{aviso.Mensaje} ({aviso.Codigo})";
            MostrarNotificacion(aviso.Tipo, mensaje);
        });
    }

    private bool ModalAbiertoEnCarcasa() =>
        UsuariosActiva is { MostrarModalNuevoUsuario: true } or { MostrarPanelRoles: true }
        || ProductosAhorroActiva is { MostrarEditorProducto: true } or { MostrarFormularioCambio: true }
        || TiposActiva is { MostrarEdicion: true }
        || CatalogosActiva is { MostrarReferencia: true }
        || SuplenciaActiva is { MostrarCierre: true }
        || ConfirmacionCreditoActiva is { MostrarConfirmacion: true }
        || FormularioFlotanteActivo is { MostrarFormularioFlotante: true }
        || MostrarModalApariencia;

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
            await Task.Delay(DuracionNotificacion, _reloj, ct).ConfigureAwait(false);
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
