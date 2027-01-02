using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace SICAFIN.Escritorio.Controles.Dialogos;

/// <summary>Presenta una guía informativa sin permitir operaciones sobre la carcasa.</summary>
public sealed partial class CapaAsistenteGuiado : UserControl
{
    private MainWindowViewModel? _modelo;
    private Window? _ventana;
    private Control? _focoPrevio;
    private Control? _ultimoFocoCarcasa;
    private bool _adjunto;
    private bool _posicionPendiente;
    private bool _resolverPendiente;
    private int _versionVisual;

    public CapaAsistenteGuiado() => InitializeComponent();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _adjunto = true;
        _ventana = TopLevel.GetTopLevel(this) as Window;
        if (_ventana is not null)
        {
            _ventana.GotFocus += AlCambiarFoco;
            _ventana.AddHandler(KeyDownEvent, AlPresionarTecla, RoutingStrategies.Tunnel);
            _ventana.LayoutUpdated += AlActualizarLayout;
        }

        SizeChanged += AlCambiarTamano;
        ActualThemeVariantChanged += AlCambiarTema;
        DataContextChanged += AlCambiarContexto;
        SuscribirModelo(DataContext as MainWindowViewModel);

        if (IsVisible)
        {
            Abrir();
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _adjunto = false;
        _versionVisual++;
        _posicionPendiente = false;
        _resolverPendiente = false;
        SizeChanged -= AlCambiarTamano;
        ActualThemeVariantChanged -= AlCambiarTema;
        DataContextChanged -= AlCambiarContexto;
        SuscribirModelo(null);
        CambiarObjetivo(null);

        if (_ventana is not null)
        {
            _ventana.GotFocus -= AlCambiarFoco;
            _ventana.RemoveHandler(KeyDownEvent, AlPresionarTecla);
            _ventana.LayoutUpdated -= AlActualizarLayout;
        }

        _ventana = null;
        _focoPrevio = null;
        _ultimoFocoCarcasa = null;
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (!_adjunto || change.Property != IsVisibleProperty)
        {
            return;
        }

        if (IsVisible)
        {
            Abrir();
        }
        else
        {
            Cerrar();
        }
    }

    private void Abrir()
    {
        var foco = _ventana?.FocusManager?.GetFocusedElement() as Control;
        _focoPrevio = PerteneceCarcasa(foco) ? foco : _ultimoFocoCarcasa;
        Opacity = 0;
        AplicarTema();
        SolicitarPosicion(resolver: true);
        EnfocarAsistente();
    }

    private void Cerrar()
    {
        _versionVisual++;
        _posicionPendiente = false;
        _resolverPendiente = false;
        CambiarObjetivo(null);
        var previo = _focoPrevio;
        _focoPrevio = null;
        var version = _versionVisual;
        Dispatcher.UIThread.Post(() =>
        {
            if (!_adjunto || IsVisible || version != _versionVisual
                || _modelo is not { EstaAutenticado: true, SesionBloqueada: false, MostrarDialogoConexion: false })
            {
                return;
            }

            if (previo is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true } && previo.IsAttachedToVisualTree())
            {
                previo.Focus();
                return;
            }

            _ventana?.FindControl<Control>("BarraSuperiorPrincipal")?
                .FindControl<Button>("AbrirAsistenteGlobal")?.Focus();
        }, DispatcherPriority.Loaded);
    }

    private void EnfocarAsistente()
    {
        var version = _versionVisual;
        Dispatcher.UIThread.Post(() =>
        {
            if (_adjunto && IsEffectivelyVisible && version == _versionVisual)
            {
                CerrarAsistente.Focus();
            }
        }, DispatcherPriority.Loaded);
    }

    private static bool PerteneceCarcasa(Control? control) =>
        control?.GetVisualAncestors().OfType<Control>().Any(c => c.Name == "CarcasaPrincipal") == true;

    private void AlCambiarFoco(object? sender, FocusChangedEventArgs e)
    {
        if (!IsVisible && e.Source is Control control && PerteneceCarcasa(control))
        {
            _ultimoFocoCarcasa = control;
        }
    }

    private void AlPresionarTecla(object? sender, KeyEventArgs e)
    {
        if (!IsEffectivelyVisible || e.Handled || e.Key != Key.Escape || e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        if (_modelo is { SesionBloqueada: false, MostrarDialogoConexion: false } modelo
            && modelo.CerrarAyudaCommand.CanExecute(null))
        {
            modelo.CerrarAyudaCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void AlCambiarContexto(object? sender, EventArgs e)
    {
        SuscribirModelo(DataContext as MainWindowViewModel);
        SolicitarPosicion(resolver: true);
    }

    private void SuscribirModelo(MainWindowViewModel? modelo)
    {
        if (_modelo is not null)
        {
            _modelo.PropertyChanged -= AlCambiarModelo;
        }

        _modelo = modelo;
        if (_modelo is not null)
        {
            _modelo.PropertyChanged += AlCambiarModelo;
        }
    }

    private void AlCambiarModelo(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainWindowViewModel.PasoAyuda)
            or nameof(MainWindowViewModel.MostrarGuiaAyuda)
            or nameof(MainWindowViewModel.AnclaPasoAsistente)
            or nameof(MainWindowViewModel.NombreObjetivoPasoAsistente)
            or nameof(MainWindowViewModel.RegionPasoAsistente)
            or nameof(MainWindowViewModel.PantallaActiva))
        {
            SolicitarPosicion(resolver: true);
        }

        if (e.PropertyName is nameof(MainWindowViewModel.PasoAyuda) or nameof(MainWindowViewModel.MostrarGuiaAyuda))
        {
            EnfocarAsistente();
        }
    }

    private void AlCambiarTamano(object? sender, SizeChangedEventArgs e) => SolicitarPosicion();

    private void AlCambiarTema(object? sender, EventArgs e)
    {
        AplicarTema();
        SolicitarPosicion();
    }

    private void AplicarTema()
    {
        var opacidad = ActualThemeVariant == ThemeVariant.Dark ? 1.0 : 0.86;
        VeloSuperior.Opacity = opacidad;
        VeloInferior.Opacity = opacidad;
        VeloIzquierdo.Opacity = opacidad;
        VeloDerecho.Opacity = opacidad;
    }

    /// <summary>Encola el cálculo después del layout de la nueva pantalla o del desplazamiento.</summary>
    private void SolicitarPosicion(bool resolver = false)
    {
        if (!_adjunto || !IsVisible)
        {
            return;
        }

        _resolverPendiente |= resolver;
        if (_posicionPendiente)
        {
            return;
        }

        _posicionPendiente = true;
        var version = _versionVisual;
        Dispatcher.UIThread.Post(() =>
        {
            if (!_adjunto || !IsEffectivelyVisible || version != _versionVisual)
            {
                return;
            }

            _posicionPendiente = false;
            if (_resolverPendiente)
            {
                _resolverPendiente = false;
                ResolverObjetivo();
                // BringIntoView puede cambiar la posición mediante el ScrollViewer.
                SolicitarPosicion();
                return;
            }

            Posicionar();
            Opacity = 1;
        }, DispatcherPriority.Loaded);
    }
}
