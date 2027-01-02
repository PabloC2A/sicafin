using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Controles.Dialogos;
using SICAFIN.Escritorio.Navegacion;

namespace SICAFIN.Escritorio;

/// <summary>Ventana principal de SICAFIN.</summary>
public sealed partial class MainWindow : Window
{
    private PixelRect? _ultimaPantalla;
    private readonly CapaBloqueoSesion _capaSesion;

    /// <summary>Crea la ventana principal.</summary>
    public MainWindow()
    {
        InitializeComponent();
        _capaSesion = this.FindControl<CapaBloqueoSesion>("CapaSesion")
            ?? throw new InvalidOperationException("No se encontró la capa de bloqueo.");
        AddHandler(KeyDownEvent, AlPresionarTecla, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerPressedEvent, AlPresionarPuntero, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerWheelChangedEvent, AlGirarRueda, RoutingStrategies.Tunnel, handledEventsToo: true);
        PositionChanged += AlCambiarPosicion;
    }

    /// <inheritdoc />
    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        var geometria = AdaptadorPantallaVentana.AplicarAVentanaPrincipal(this);
        _ultimaPantalla = Screens?.ScreenFromWindow(this)?.WorkingArea;

        if (DataContext is MainWindowViewModel vm)
        {
            vm.SolicitarCerrarVentanasSuperpuestas = CerrarVentanasSuperpuestas;
            var anchoReferencia = geometria is not null
                ? (geometria.EstadoInicial == WindowState.Maximized
                    ? (_ultimaPantalla?.Width ?? 0) / Math.Max(0.25, Screens?.ScreenFromWindow(this)?.Scaling ?? 1.0)
                    : geometria.AnchoDip)
                : ClientSize.Width;

            if (anchoReferencia > 0)
            {
                vm.AjustarBarraLateralPorAncho(anchoReferencia);
            }
        }
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ClientSizeProperty
            && DataContext is MainWindowViewModel vm
            && ClientSize.Width > 0)
        {
            vm.AjustarBarraLateralPorAncho(ClientSize.Width);
        }
    }

    /// <inheritdoc />
    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (DataContext is MainWindowViewModel vm
            && DebePosponerCierre(e.CloseReason, vm.HayComandoEscrituraSinResolver))
        {
            const string mensaje = "Hay una operación de escritura pendiente. Espere a que termine o verifique su resultado antes de cerrar.";
            if (vm.EstaAutenticado)
            {
                vm.MensajeEstado = mensaje;
            }
            else
            {
                vm.MostrarNotificacion(TipoNotificacion.Error, mensaje, "Verificación pendiente");
            }

            e.Cancel = true;
            return;
        }

        base.OnClosing(e);
    }

    internal static bool DebePosponerCierre(WindowCloseReason motivo, bool escrituraSinResolver) =>
        motivo == WindowCloseReason.WindowClosing && escrituraSinResolver;

    /// <inheritdoc />
    protected override void OnClosed(EventArgs e)
    {
        if (DataContext is MainWindowViewModel vm && ReferenceEquals(vm.SolicitarCerrarVentanasSuperpuestas?.Target, this))
        {
            vm.SolicitarCerrarVentanasSuperpuestas = null;
        }

        PositionChanged -= AlCambiarPosicion;
        RemoveHandler(KeyDownEvent, AlPresionarTecla);
        RemoveHandler(PointerPressedEvent, AlPresionarPuntero);
        RemoveHandler(PointerWheelChangedEvent, AlGirarRueda);
        base.OnClosed(e);
    }

    private void CerrarVentanasSuperpuestas()
    {
        foreach (var descendiente in this.GetVisualDescendants().ToArray())
        {
            if (descendiente is ComboBox { IsDropDownOpen: true } combo)
            {
                combo.IsDropDownOpen = false;
            }
            else if (descendiente is AutoCompleteBox { IsDropDownOpen: true } autoComplete)
            {
                autoComplete.IsDropDownOpen = false;
            }
            else if (descendiente is CalendarDatePicker { IsDropDownOpen: true } calendario)
            {
                calendario.IsDropDownOpen = false;
            }
            else if (descendiente is MenuItem menuItem)
            {
                menuItem.Close();
            }
            else if (descendiente is Menu menu)
            {
                menu.Close();
            }
            else if (descendiente is Popup { IsOpen: true, TemplatedParent: null } popup)
            {
                popup.Close();
                popup.SetCurrentValue(Popup.IsOpenProperty, false);
            }

            if (descendiente is Control control)
            {
                if (control is Button { Flyout: { IsOpen: true } flyout })
                {
                    flyout.Hide();
                }

                if (control.ContextFlyout is { IsOpen: true } contextFlyout)
                {
                    contextFlyout.Hide();
                }

                if (FlyoutBase.GetAttachedFlyout(control) is { IsOpen: true } attachedFlyout)
                {
                    attachedFlyout.Hide();
                }

                control.ContextMenu?.Close();
                if (ToolTip.GetIsOpen(control))
                {
                    ToolTip.SetIsOpen(control, false);
                }
            }
        }

        foreach (var ventanaHija in OwnedWindows.ToArray())
        {
            ventanaHija.Close();
        }
    }

    private bool DentroDeBloqueo(object? origen) =>
        ReferenceEquals(origen, _capaSesion)
        || origen is Visual visual && _capaSesion.IsVisualAncestorOf(visual);

    private void AlPresionarTecla(object? sender, KeyEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm)
        {
            return;
        }

        vm.RegistrarActividad();
        if (vm.SesionBloqueada && (!DentroDeBloqueo(e.Source)
            || (e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.Key == Key.K)))
        {
            e.Handled = true;
        }
    }

    private void AlPresionarPuntero(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is MainWindowViewModel vm)
        {
            vm.RegistrarActividad();
            if (vm.SesionBloqueada && !DentroDeBloqueo(e.Source))
            {
                e.Handled = true;
            }
        }
    }

    private void AlGirarRueda(object? sender, PointerWheelEventArgs e)
    {
        if (DataContext is MainWindowViewModel vm)
        {
            vm.RegistrarActividad();
            if (vm.SesionBloqueada && !DentroDeBloqueo(e.Source))
            {
                e.Handled = true;
            }
        }
    }

    private void AlCambiarPosicion(object? sender, PixelPointEventArgs e)
    {
        var pantallaActual = Screens?.ScreenFromWindow(this);
        if (pantallaActual is null || pantallaActual.WorkingArea == _ultimaPantalla)
        {
            return;
        }

        _ultimaPantalla = pantallaActual.WorkingArea;
        AdaptadorPantallaVentana.ReajustarLimitesParaPantallaActual(this);
    }

    // Manejador de evento: el async void es obligado; una falla al abrir el diálogo no debe
    // cerrar la aplicación, así que se registra y la ventana principal sigue abierta.
    private async void AbrirAcercaDe(object? sender, EventArgs e)
    {
        if (DataContext is MainWindowViewModel { SesionBloqueada: true })
        {
            return;
        }

        await PresentadorAcercaDe.MostrarAsync(this).ConfigureAwait(true);
    }
}
