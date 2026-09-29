using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Material.Icons;

namespace SICAFIN.Desktop.Controls.Primitives;

/// <summary>
/// Contenido icono + texto para botones y encabezados (icono 18px + texto semibold).
/// Centraliza el patrón que se repetía en cada pantalla: cambiar aquí aplica a todas.
/// </summary>
public sealed partial class IconLabel : UserControl
{
    public static readonly StyledProperty<MaterialIconKind> IconProperty =
        AvaloniaProperty.Register<IconLabel, MaterialIconKind>(nameof(Icon), MaterialIconKind.HelpCircleOutline);

    public static readonly StyledProperty<string> TextProperty =
        AvaloniaProperty.Register<IconLabel, string>(nameof(Text), string.Empty);

    public static readonly StyledProperty<IBrush?> IconBrushProperty =
        AvaloniaProperty.Register<IconLabel, IBrush?>(nameof(IconBrush));

    public static readonly StyledProperty<double> IconSizeProperty =
        AvaloniaProperty.Register<IconLabel, double>(nameof(IconSize), 18);

    public MaterialIconKind Icon
    {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public string Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public IBrush? IconBrush
    {
        get => GetValue(IconBrushProperty);
        set => SetValue(IconBrushProperty, value);
    }

    public double IconSize
    {
        get => GetValue(IconSizeProperty);
        set => SetValue(IconSizeProperty, value);
    }

    public IconLabel()
    {
        InitializeComponent();
    }
}
