using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace SICAFIN.Escritorio.Controles.Dialogos;

/// <summary>Velo compartido para presentar una superficie centrada o lateral sobre la ventana.</summary>
public sealed class CapaDialogo : Grid
{
    private IInputElement? _focoPrevio;

    /// <summary>Propiedad que selecciona la posición lateral.</summary>
    public static readonly StyledProperty<bool> LateralProperty =
        AvaloniaProperty.Register<CapaDialogo, bool>(nameof(Lateral));

    /// <summary>Propiedad de ancho solicitado para la presentación centrada.</summary>
    public static readonly StyledProperty<double> AnchoPreferidoProperty =
        AvaloniaProperty.Register<CapaDialogo, double>(nameof(AnchoPreferido), 640);

    /// <summary>Propiedad de la acción que cierra el formulario.</summary>
    public static readonly StyledProperty<ICommand?> ComandoCerrarProperty =
        AvaloniaProperty.Register<CapaDialogo, ICommand?>(nameof(ComandoCerrar));

    /// <summary>Inicializa el ciclo de teclado del diálogo.</summary>
    public CapaDialogo()
    {
        Focusable = true;
        KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.Cycle);
    }

    /// <summary>Indica si la superficie se ancla al borde derecho.</summary>
    public bool Lateral
    {
        get => GetValue(LateralProperty);
        set => SetValue(LateralProperty, value);
    }

    /// <summary>Ancho máximo solicitado antes de ajustar al espacio disponible.</summary>
    public double AnchoPreferido
    {
        get => GetValue(AnchoPreferidoProperty);
        set => SetValue(AnchoPreferidoProperty, value);
    }

    /// <summary>Acción asociada a Escape cuando no hay un calendario abierto.</summary>
    public ICommand? ComandoCerrar
    {
        get => GetValue(ComandoCerrarProperty);
        set => SetValue(ComandoCerrarProperty, value);
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size arrangeSize)
    {
        if (Children is [SuperficieModal superficie])
        {
            superficie.Configurar(Lateral, arrangeSize, AnchoPreferido, superficie.Child);
        }

        return base.ArrangeOverride(arrangeSize);
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsVisibleProperty)
        {
            if (IsVisible)
            {
                _focoPrevio = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
                Dispatcher.UIThread.Post(() =>
                {
                    if (!IsEffectivelyVisible)
                    {
                        return;
                    }

                    _focoPrevio ??= TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
                    var primeroEnfocable = this.GetVisualDescendants()
                        .OfType<InputElement>()
                        .Where(e => e.Focusable && KeyboardNavigation.GetIsTabStop(e) && e.IsEffectivelyEnabled && e.IsEffectivelyVisible)
                        .OrderBy(e => ObtenerTabIndexEfectivo(e, this))
                        .FirstOrDefault();
                    if (primeroEnfocable is not null)
                    {
                        primeroEnfocable.Focus();
                    }
                    else
                    {
                        Focus();
                    }
                }, DispatcherPriority.Loaded);
            }
            else
            {
                if (Children is [SuperficieModal superficie])
                {
                    superficie.ReiniciarPresentacion();
                }

                var previo = _focoPrevio;
                _focoPrevio = null;
                if (previo is Control controlPrevio && controlPrevio.IsEffectivelyVisible && controlPrevio.IsEffectivelyEnabled)
                {
                    Dispatcher.UIThread.Post(() =>
                    {
                        if (!IsVisible && controlPrevio.IsEffectivelyVisible && controlPrevio.IsEffectivelyEnabled)
                        {
                            controlPrevio.Focus();
                        }
                    }, DispatcherPriority.Loaded);
                }
            }
        }
    }

    private static int ObtenerTabIndexEfectivo(InputElement elemento, Visual limite)
    {
        var masExterno = int.MaxValue;
        for (Visual? actual = elemento; actual is not null && !ReferenceEquals(actual, limite); actual = actual.GetVisualParent())
        {
            if (actual is InputElement entrada)
            {
                var indice = KeyboardNavigation.GetTabIndex(entrada);
                if (indice != int.MaxValue)
                {
                    masExterno = indice;
                }
            }
        }

        return masExterno;
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _focoPrevio = null;
        base.OnDetachedFromVisualTree(e);
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || e.Key != Key.Escape || e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        var calendario = this.GetVisualDescendants().OfType<CalendarDatePicker>().FirstOrDefault(c => c.IsDropDownOpen);
        if (calendario is not null)
        {
            calendario.IsDropDownOpen = false;
            e.Handled = true;
        }
        else if (ComandoCerrar is { } cerrar && cerrar.CanExecute(null))
        {
            cerrar.Execute(null);
            e.Handled = true;
        }
    }
}
