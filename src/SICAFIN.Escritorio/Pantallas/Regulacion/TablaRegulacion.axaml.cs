using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace SICAFIN.Escritorio.Pantallas.Regulacion;

public sealed partial class TablaRegulacion : UserControl
{
    public static readonly StyledProperty<string> ColumnasProperty =
        AvaloniaProperty.Register<TablaRegulacion, string>(nameof(Columnas), "*,*,*,*,*");

    public static readonly StyledProperty<double> AnchoMinimoProperty =
        AvaloniaProperty.Register<TablaRegulacion, double>(nameof(AnchoMinimo), 650);

    public static readonly AttachedProperty<string?> DistribucionProperty =
        AvaloniaProperty.RegisterAttached<TablaRegulacion, Grid, string?>("Distribucion");

    public static readonly StyledProperty<int> ColumnaNumericaProperty =
        AvaloniaProperty.Register<TablaRegulacion, int>(nameof(ColumnaNumerica), -1);

    public static readonly AttachedProperty<int> AlinearColumnaProperty =
        AvaloniaProperty.RegisterAttached<TablaRegulacion, TextBlock, int>("AlinearColumna", -1);

    public static readonly StyledProperty<bool> MostrarInsigniaAlertaProperty =
        AvaloniaProperty.Register<TablaRegulacion, bool>(nameof(MostrarInsigniaAlerta));

    public static FuncValueConverter<string, string> TipoAlerta { get; } = new(estado => estado switch
    {
        "Abierta" => "activa",
        "En gestión" => "pendiente",
        _ => "inactiva",
    });

    public bool MostrarInsigniaAlerta
    {
        get => GetValue(MostrarInsigniaAlertaProperty);
        set => SetValue(MostrarInsigniaAlertaProperty, value);
    }

    static TablaRegulacion()
    {
        DistribucionProperty.Changed.AddClassHandler<Grid>((grilla, cambio) =>
        {
            if (cambio.NewValue is string columnas)
            {
                grilla.ColumnDefinitions = ColumnDefinitions.Parse(columnas);
            }
        });
        AlinearColumnaProperty.Changed.AddClassHandler<TextBlock>((celda, cambio) =>
        {
            celda.SetCurrentValue(
                TextBlock.TextAlignmentProperty,
                cambio.NewValue is int columna && columna == Grid.GetColumn(celda) ? TextAlignment.Right : TextAlignment.Left);
        });
    }

    public TablaRegulacion() => InitializeComponent();

    public string Columnas
    {
        get => GetValue(ColumnasProperty);
        set => SetValue(ColumnasProperty, value);
    }

    public double AnchoMinimo
    {
        get => GetValue(AnchoMinimoProperty);
        set => SetValue(AnchoMinimoProperty, value);
    }

    public int ColumnaNumerica
    {
        get => GetValue(ColumnaNumericaProperty);
        set => SetValue(ColumnaNumericaProperty, value);
    }

    public static string? GetDistribucion(Grid grilla) => grilla.GetValue(DistribucionProperty);

    public static void SetDistribucion(Grid grilla, string? columnas) => grilla.SetValue(DistribucionProperty, columnas);

    public static int GetAlinearColumna(TextBlock celda) => celda.GetValue(AlinearColumnaProperty);

    public static void SetAlinearColumna(TextBlock celda, int columna) => celda.SetValue(AlinearColumnaProperty, columna);
}
