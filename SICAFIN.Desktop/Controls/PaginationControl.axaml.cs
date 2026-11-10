using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Desktop.Controls;

public sealed partial class PaginationControl : UserControl
{
    public static readonly AttachedProperty<bool> IsCurrentProperty =
        AvaloniaProperty.RegisterAttached<PaginationControl, Button, bool>("IsCurrent");

    static PaginationControl()
    {
        IsCurrentProperty.Changed.AddClassHandler<Button>((button, _) =>
            button.Classes.Set("current", GetIsCurrent(button)));
    }

    public static bool GetIsCurrent(Button button) => button.GetValue(IsCurrentProperty);
    public static void SetIsCurrent(Button button, bool value) => button.SetValue(IsCurrentProperty, value);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BoundsProperty)
            PseudoClasses.Set(":narrow", Bounds.Width < 1120);
    }

    public PaginationControl()
    {
        InitializeComponent();
    }
}
