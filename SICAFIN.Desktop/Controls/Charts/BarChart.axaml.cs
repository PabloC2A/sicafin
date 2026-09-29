using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Desktop.Controls.Charts;

public sealed partial class BarChart : UserControl
{
    public static readonly StyledProperty<IList<DatoGrafico>?> ItemsProperty =
        AvaloniaProperty.Register<BarChart, IList<DatoGrafico>?>(nameof(Items));

    public static readonly StyledProperty<double> MaximoProperty =
        AvaloniaProperty.Register<BarChart, double>(nameof(Maximo), 1);

    public static readonly StyledProperty<string> TextoVacioProperty =
        AvaloniaProperty.Register<BarChart, string>(nameof(TextoVacio), "Sin datos en el período");

    public IList<DatoGrafico>? Items
    {
        get => GetValue(ItemsProperty);
        set => SetValue(ItemsProperty, value);
    }

    public double Maximo
    {
        get => GetValue(MaximoProperty);
        set => SetValue(MaximoProperty, value);
    }

    public string TextoVacio
    {
        get => GetValue(TextoVacioProperty);
        set => SetValue(TextoVacioProperty, value);
    }

    public BarChart()
    {
        InitializeComponent();
    }
}
