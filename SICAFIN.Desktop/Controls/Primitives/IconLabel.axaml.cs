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

    public static readonly StyledProperty<double> GapProperty =
        AvaloniaProperty.Register<IconLabel, double>(nameof(Gap), 6);

    public static readonly StyledProperty<bool> IsBoldProperty =
        AvaloniaProperty.Register<IconLabel, bool>(nameof(IsBold), true);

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

    public double Gap
    {
        get => GetValue(GapProperty);
        set => SetValue(GapProperty, value);
    }

    public bool IsBold
    {
        get => GetValue(IsBoldProperty);
        set => SetValue(IsBoldProperty, value);
    }

    public IconLabel()
    {
        InitializeComponent();
        UpdateWeight();
        var label = this.FindControl<TextBlock>("LabelText");
        if (label is not null)
        {
            label.PropertyChanged += (_, change) =>
            {
                if (change.Property == TextBlock.ForegroundProperty)
                {
                    UpdateIconBrush();
                }
            };
        }

        UpdateIconBrush();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IconBrushProperty)
        {
            UpdateIconBrush();
        }

        if (change.Property == IsBoldProperty)
        {
            UpdateWeight();
        }
    }

    private void UpdateIconBrush()
    {
        var icon = this.FindControl<Material.Icons.Avalonia.MaterialIcon>("LabelIcon");
        var label = this.FindControl<TextBlock>("LabelText");
        if (icon is not null && label is not null)
        {
            // Sin color explícito, el icono acompaña al texto, también al cambiar de tema.
            icon.Foreground = IconBrush ?? label.Foreground;
        }
    }

    private void UpdateWeight()
    {
        var label = this.FindControl<TextBlock>("LabelText");
        if (label is null)
        {
            return;
        }

        label.FontWeight = IsBold ? Avalonia.Media.FontWeight.SemiBold : Avalonia.Media.FontWeight.Normal;
    }
}
