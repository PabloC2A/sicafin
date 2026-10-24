using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Desktop.Controls.Charts;

public sealed partial class LineChart : UserControl
{
    public static readonly StyledProperty<IList<DatoGrafico>?> PuntosProperty =
        AvaloniaProperty.Register<LineChart, IList<DatoGrafico>?>(nameof(Puntos));

    public static readonly StyledProperty<double> MaximoProperty =
        AvaloniaProperty.Register<LineChart, double>(nameof(Maximo), 1);

    public static readonly StyledProperty<double> MinimoProperty =
        AvaloniaProperty.Register<LineChart, double>(nameof(Minimo), 0);

    public static readonly StyledProperty<double> AnchoProperty =
        AvaloniaProperty.Register<LineChart, double>(nameof(Ancho), 560);

    public static readonly StyledProperty<double> AltoProperty =
        AvaloniaProperty.Register<LineChart, double>(nameof(Alto), 220);

    public static readonly StyledProperty<string> PrefijoYProperty =
        AvaloniaProperty.Register<LineChart, string>(nameof(PrefijoY), string.Empty);

    public static readonly StyledProperty<string> TextoVacioProperty =
        AvaloniaProperty.Register<LineChart, string>(nameof(TextoVacio), "Sin datos en el período");

    public static readonly StyledProperty<bool> EsFlujoFinancieroProperty =
        AvaloniaProperty.Register<LineChart, bool>(nameof(EsFlujoFinanciero));

    public IList<DatoGrafico>? Puntos
    {
        get => GetValue(PuntosProperty);
        set => SetValue(PuntosProperty, value);
    }

    public double Maximo
    {
        get => GetValue(MaximoProperty);
        set => SetValue(MaximoProperty, value);
    }

    public double Minimo
    {
        get => GetValue(MinimoProperty);
        set => SetValue(MinimoProperty, value);
    }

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

    public string PrefijoY
    {
        get => GetValue(PrefijoYProperty);
        set => SetValue(PrefijoYProperty, value);
    }

    public string TextoVacio
    {
        get => GetValue(TextoVacioProperty);
        set => SetValue(TextoVacioProperty, value);
    }

    public bool EsFlujoFinanciero
    {
        get => GetValue(EsFlujoFinancieroProperty);
        set => SetValue(EsFlujoFinancieroProperty, value);
    }

    public LineChart()
    {
        InitializeComponent();
        ActualThemeVariantChanged += (_, _) => Dibujar();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == PuntosProperty
            || change.Property == MaximoProperty
            || change.Property == MinimoProperty
            || change.Property == EsFlujoFinancieroProperty
            || change.Property == BoundsProperty
            || change.Property == AltoProperty
            || change.Property == AnchoProperty
            || change.Property == PrefijoYProperty
            || change.Property == TextoVacioProperty)
        {
            Dibujar();
        }
    }

    protected override void OnLoaded(Avalonia.Interactivity.RoutedEventArgs e)
    {
        base.OnLoaded(e);
        Dibujar();
    }

    private void Dibujar() => GeometriaLinea.Dibujar(
        this.FindControl<Canvas>("Lienzo"),
        Puntos,
        Minimo,
        Maximo,
        Bounds.Width > 0 ? Bounds.Width : Ancho,
        Alto,
        PrefijoY,
        TextoVacio,
        EsFlujoFinanciero);
}
