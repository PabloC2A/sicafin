using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Material.Icons;

namespace SICAFIN.Desktop.Controls.Cards;

public sealed partial class KpiCard : UserControl
{
    public static readonly StyledProperty<MaterialIconKind> IconKindProperty =
        AvaloniaProperty.Register<KpiCard, MaterialIconKind>(nameof(IconKind));

    public static readonly StyledProperty<string> EtiquetaProperty =
        AvaloniaProperty.Register<KpiCard, string>(nameof(Etiqueta), string.Empty);

    public static readonly StyledProperty<string?> ValorProperty =
        AvaloniaProperty.Register<KpiCard, string?>(nameof(Valor));

    public static readonly StyledProperty<string?> SubtextoProperty =
        AvaloniaProperty.Register<KpiCard, string?>(nameof(Subtexto));

    public static readonly StyledProperty<string?> TendenciaTextoProperty =
        AvaloniaProperty.Register<KpiCard, string?>(nameof(TendenciaTexto));

    public static readonly StyledProperty<string> TendenciaKindProperty =
        AvaloniaProperty.Register<KpiCard, string>(nameof(TendenciaKind), "neutra");

    public static readonly StyledProperty<IBrush?> AcentoProperty =
        AvaloniaProperty.Register<KpiCard, IBrush?>(nameof(Acento));

    public MaterialIconKind IconKind
    {
        get => GetValue(IconKindProperty);
        set => SetValue(IconKindProperty, value);
    }

    public string Etiqueta
    {
        get => GetValue(EtiquetaProperty);
        set => SetValue(EtiquetaProperty, value);
    }

    public string? Valor
    {
        get => GetValue(ValorProperty);
        set => SetValue(ValorProperty, value);
    }

    public string? Subtexto
    {
        get => GetValue(SubtextoProperty);
        set => SetValue(SubtextoProperty, value);
    }

    public string? TendenciaTexto
    {
        get => GetValue(TendenciaTextoProperty);
        set => SetValue(TendenciaTextoProperty, value);
    }

    public string TendenciaKind
    {
        get => GetValue(TendenciaKindProperty);
        set => SetValue(TendenciaKindProperty, value);
    }

    public IBrush? Acento
    {
        get => GetValue(AcentoProperty);
        set => SetValue(AcentoProperty, value);
    }

    public KpiCard()
    {
        InitializeComponent();
        ActualThemeVariantChanged += (_, _) => RefreshTrend();
    }
    private void RefreshTrend()
    {
        if (this.FindControl<TextBlock>("TrendText") is { } trend)
            trend.SetCurrentValue(TextBlock.ForegroundProperty,
                (IBrush?)TendenciaKindAPincelConverter.Instancia.Convert(
                    TendenciaKind, typeof(IBrush), null, System.Globalization.CultureInfo.InvariantCulture));
    }
}
