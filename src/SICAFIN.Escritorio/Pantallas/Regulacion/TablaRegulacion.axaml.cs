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

    public static readonly StyledProperty<string> ColumnasNumericasProperty =
        AvaloniaProperty.Register<TablaRegulacion, string>(nameof(ColumnasNumericas), string.Empty);

    public static readonly DirectProperty<TablaRegulacion, string> IndicesNumericosProperty =
        AvaloniaProperty.RegisterDirect<TablaRegulacion, string>(nameof(IndicesNumericos), x => x.IndicesNumericos);

    public static readonly AttachedProperty<string?> NumericasProperty =
        AvaloniaProperty.RegisterAttached<TablaRegulacion, TextBlock, string?>("Numericas");

    private string _indicesNumericos = string.Empty;
    public string IndicesNumericos
    {
        get => _indicesNumericos;
        private set => SetAndRaise(IndicesNumericosProperty, ref _indicesNumericos, value);
    }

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

    private static readonly FontFeatureCollection NumerosTabulares = FontFeatureCollection.Parse("tnum");

    static TablaRegulacion()
    {
        ColumnaNumericaProperty.Changed.AddClassHandler<TablaRegulacion>((tabla, _) => tabla.ActualizarIndices());
        ColumnasNumericasProperty.Changed.AddClassHandler<TablaRegulacion>((tabla, _) => tabla.ActualizarIndices());
        NumericasProperty.Changed.AddClassHandler<TextBlock>((celda, cambio) =>
        {
            var numerica = cambio.NewValue is string indices && indices.Split(',', StringSplitOptions.TrimEntries)
                .Any(x => int.TryParse(x, out var indice) && indice == Grid.GetColumn(celda));
            celda.SetCurrentValue(TextBlock.TextAlignmentProperty, numerica ? TextAlignment.Right : TextAlignment.Left);
            celda.SetCurrentValue(TextBlock.FontFeaturesProperty, numerica ? NumerosTabulares : null);
        });
        DistribucionProperty.Changed.AddClassHandler<Grid>((grilla, cambio) =>
        {
            if (cambio.NewValue is string columnas)
            {
                try
                {
                    grilla.ColumnDefinitions = ColumnDefinitions.Parse(columnas);
                }
                catch (FormatException ex)
                {
                    throw new ArgumentException("Distribución de columnas inválida.", nameof(columnas), ex);
                }
            }
        });
        AlinearColumnaProperty.Changed.AddClassHandler<TextBlock>((celda, cambio) =>
        {
            var numerica = cambio.NewValue is int columna && columna == Grid.GetColumn(celda);
            celda.SetCurrentValue(TextBlock.TextAlignmentProperty, numerica ? TextAlignment.Right : TextAlignment.Left);
            if (numerica)
            {
                celda.SetCurrentValue(TextBlock.FontFeaturesProperty, NumerosTabulares);
            }
        });
    }

    private void ActualizarIndices() => IndicesNumericos = !string.IsNullOrWhiteSpace(ColumnasNumericas)
        ? ColumnasNumericas
        : ColumnaNumerica >= 0 ? ColumnaNumerica.ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty;

    public string ColumnasNumericas
    {
        get => GetValue(ColumnasNumericasProperty);
        set => SetValue(ColumnasNumericasProperty, value);
    }

    public static string? GetNumericas(TextBlock celda) => celda.GetValue(NumericasProperty);
    public static void SetNumericas(TextBlock celda, string? indices) => celda.SetValue(NumericasProperty, indices);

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
