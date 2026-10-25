using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace SICAFIN.Desktop.Controls.Forms;

/// <summary>
/// Separa las solicitudes de visibilidad del popup de las del formulario.
/// La lista conserva su propio scroll, pero sus opciones no desplazan la página.
/// </summary>
public sealed class DesplegableEstable
{
    private DesplegableEstable() { }

    public static readonly AttachedProperty<bool> ActivoProperty =
        AvaloniaProperty.RegisterAttached<DesplegableEstable, ComboBox, bool>("Activo");

    static DesplegableEstable() => ActivoProperty.Changed.AddClassHandler<ComboBox>((combo, cambio) =>
    {
        if (cambio.NewValue is true)
            combo.AddHandler(Control.RequestBringIntoViewEvent, AislarPopup, RoutingStrategies.Bubble);
        else
            combo.RemoveHandler(Control.RequestBringIntoViewEvent, AislarPopup);
    });

    public static bool GetActivo(ComboBox combo) => combo.GetValue(ActivoProperty);
    public static void SetActivo(ComboBox combo, bool value) => combo.SetValue(ActivoProperty, value);

    private static void AislarPopup(object? sender, RequestBringIntoViewEventArgs e)
    {
        if (sender is ComboBox { IsDropDownOpen: true } combo && e.TargetObject is { } target
            && target != combo && !combo.IsVisualAncestorOf(target))
            e.Handled = true;
    }
}
