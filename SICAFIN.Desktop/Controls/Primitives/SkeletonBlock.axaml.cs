using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Desktop.Controls.Primitives;

public sealed partial class SkeletonBlock : UserControl
{
    public static readonly StyledProperty<double> AnchoProperty =
        AvaloniaProperty.Register<SkeletonBlock, double>(nameof(Ancho), double.NaN);

    public static readonly StyledProperty<double> AltoProperty =
        AvaloniaProperty.Register<SkeletonBlock, double>(nameof(Alto), 14);

    public static readonly StyledProperty<CornerRadius> RadioProperty =
        AvaloniaProperty.Register<SkeletonBlock, CornerRadius>(nameof(Radio), new CornerRadius(4));

    public double Ancho
    {
        get => GetValue(AnchoProperty);
        set => SetValue(AnchoProperty, value);
    }

    public double Alto
    {
        get => GetValue(AltoProperty);
        set => SetValue(AltoProperty, value);
    }

    public CornerRadius Radio
    {
        get => GetValue(RadioProperty);
        set => SetValue(RadioProperty, value);
    }

    public SkeletonBlock()
    {
        InitializeComponent();
    }
}
