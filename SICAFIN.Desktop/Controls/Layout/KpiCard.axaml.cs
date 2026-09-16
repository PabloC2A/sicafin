using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Material.Icons;
using Material.Icons.Avalonia;

namespace SICAFIN.Desktop.Controls.Layout;

/// <summary>
/// Tarjeta de indicador (home/dashboard y reports de Mifos).
/// DeltaKind: "up" (verde), "down" (rojo), "neutral" (gris).
/// </summary>
public partial class KpiCard : UserControl
{
    public static readonly StyledProperty<string> TitleProperty =
        AvaloniaProperty.Register<KpiCard, string>(nameof(Title), string.Empty);

    public static readonly StyledProperty<string> ValueProperty =
        AvaloniaProperty.Register<KpiCard, string>(nameof(Value), "--");

    public static readonly StyledProperty<string> DeltaTextProperty =
        AvaloniaProperty.Register<KpiCard, string>(nameof(DeltaText), string.Empty);

    public static readonly StyledProperty<string> DeltaKindProperty =
        AvaloniaProperty.Register<KpiCard, string>(nameof(DeltaKind), "neutral");

    public static readonly StyledProperty<MaterialIconKind> IconKindProperty =
        AvaloniaProperty.Register<KpiCard, MaterialIconKind>(nameof(IconKind), MaterialIconKind.ChartBoxOutline);

    public static readonly StyledProperty<bool> ShowDeltaProperty =
        AvaloniaProperty.Register<KpiCard, bool>(nameof(ShowDelta), true);

    public string Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public string DeltaText
    {
        get => GetValue(DeltaTextProperty);
        set => SetValue(DeltaTextProperty, value);
    }

    public string DeltaKind
    {
        get => GetValue(DeltaKindProperty);
        set => SetValue(DeltaKindProperty, value);
    }

    public MaterialIconKind IconKind
    {
        get => GetValue(IconKindProperty);
        set => SetValue(IconKindProperty, value);
    }

    public bool ShowDelta
    {
        get => GetValue(ShowDeltaProperty);
        set => SetValue(ShowDeltaProperty, value);
    }

    public KpiCard()
    {
        InitializeComponent();
        UpdateDelta();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == DeltaKindProperty
            || change.Property == DeltaTextProperty
            || change.Property == ShowDeltaProperty)
        {
            UpdateDelta();
        }
    }

    private void UpdateDelta()
    {
        var panel = this.FindControl<StackPanel>("DeltaPanel");
        var icon = this.FindControl<MaterialIcon>("DeltaIcon");
        var text = this.FindControl<TextBlock>("DeltaTextBlock");
        if (panel is null || icon is null || text is null)
        {
            return;
        }

        panel.IsVisible = ShowDelta && !string.IsNullOrWhiteSpace(DeltaText);

        var kind = DeltaKind.Trim().ToLowerInvariant();
        string resourceKey = kind switch
        {
            "up" => "SuccessColor",
            "down" => "ErrorColor",
            _ => "TextSecondaryColor",
        };
        icon.Kind = kind switch
        {
            "up" => MaterialIconKind.TrendingUp,
            "down" => MaterialIconKind.TrendingDown,
            _ => MaterialIconKind.Minus,
        };

        if (this.TryFindResource(resourceKey, out var brush) && brush is ISolidColorBrush solid)
        {
            icon.Foreground = solid;
            text.Foreground = solid;
        }
    }
}
