using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace SICAFIN.Desktop.Controls;

public sealed partial class StandardTable : UserControl
{
    public static readonly DirectProperty<StandardTable, double> ContentWidthProperty =
        AvaloniaProperty.RegisterDirect<StandardTable, double>(nameof(ContentWidth), table => table.ContentWidth);

    private double _contentWidth;
    private ScrollViewer? _viewport;
    public double ContentWidth => _contentWidth;

    public static readonly StyledProperty<double> ContentMinWidthProperty =
        AvaloniaProperty.Register<StandardTable, double>(nameof(ContentMinWidth), 0);

    /// <summary>Ancho mínimo compartido; evita comprimir las columnas al estrechar la ventana.</summary>
    public double ContentMinWidth
    {
        get => GetValue(ContentMinWidthProperty);
        set => SetValue(ContentMinWidthProperty, value);
    }

    public static readonly StyledProperty<object?> HeaderProperty =
        AvaloniaProperty.Register<StandardTable, object?>(nameof(Header));

    public static readonly StyledProperty<object?> RowsProperty =
        AvaloniaProperty.Register<StandardTable, object?>(nameof(Rows));

    public static readonly StyledProperty<Control?> FooterProperty =
        AvaloniaProperty.Register<StandardTable, Control?>(nameof(Footer));

    public object? Header
    {
        get => GetValue(HeaderProperty);
        set => SetValue(HeaderProperty, value);
    }

    public object? Rows
    {
        get => GetValue(RowsProperty);
        set => SetValue(RowsProperty, value);
    }

    /// <summary>Contenido opcional fuera del área desplazable de la tabla.</summary>
    public Control? Footer
    {
        get => GetValue(FooterProperty);
        set => SetValue(FooterProperty, value);
    }

    public StandardTable()
    {
        InitializeComponent();
        _viewport = this.FindControl<ScrollViewer>("TableViewport");
        if (_viewport is not null)
        {
            _viewport.ScrollChanged += (_, _) => UpdateContentWidth();
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == HeaderProperty && Header is Grid grid)
        {
            UpdateMinimumWidth(grid);
        }
        if (change.Property == BoundsProperty || change.Property == ContentMinWidthProperty)
        {
            // ScrollViewer mide horizontalmente sin límite. Fijar el ancho evita
            // que un texto largo expanda las columnas estrella y fuerce scroll innecesario.
            UpdateContentWidth();
        }
    }

    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        // XAML puede asignar Header antes de completar las columnas del Grid.
        if (Header is Grid grid) UpdateMinimumWidth(grid);
        UpdateContentWidth();
    }

    private void UpdateMinimumWidth(Grid grid)
    {
        double minimum = 32 + System.Math.Max(0, grid.ColumnDefinitions.Count - 1) * grid.ColumnSpacing;
        foreach (var column in grid.ColumnDefinitions)
            minimum += System.Math.Max(column.MinWidth,
                column.Width.IsAbsolute ? column.Width.Value : 0);
        SetCurrentValue(ContentMinWidthProperty, System.Math.Max(ContentMinWidth, minimum));
    }

    private void UpdateContentWidth()
    {
        var available = _viewport is { Viewport.Width: > 0 } ? _viewport.Viewport.Width : Bounds.Width - 2;
        SetAndRaise(ContentWidthProperty, ref _contentWidth, System.Math.Max(ContentMinWidth, available));
    }
}
