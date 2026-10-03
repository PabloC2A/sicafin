using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Desktop.Controls.Layout;

/// <summary>
/// Barra de filtros de listados: SearchBox + slot de filtros + Filtrar + Limpiar.
/// El slot <see cref="Filters"/> recibe ComboBox/SelectorField del consumidor.
/// </summary>
public sealed partial class FilterBar : UserControl
{
    public static readonly StyledProperty<string> SearchTextProperty =
        AvaloniaProperty.Register<FilterBar, string>(nameof(SearchText), string.Empty);

    public static readonly StyledProperty<string> SearchWatermarkProperty =
        AvaloniaProperty.Register<FilterBar, string>(nameof(SearchWatermark), "Buscar...");

    public static readonly StyledProperty<ICommand?> SearchCommandProperty =
        AvaloniaProperty.Register<FilterBar, ICommand?>(nameof(SearchCommand));

    public static readonly StyledProperty<ICommand?> ClearCommandProperty =
        AvaloniaProperty.Register<FilterBar, ICommand?>(nameof(ClearCommand));

    public static readonly StyledProperty<object?> FiltersProperty =
        AvaloniaProperty.Register<FilterBar, object?>(nameof(Filters));

    public static readonly StyledProperty<bool> ShowClearButtonProperty =
        AvaloniaProperty.Register<FilterBar, bool>(nameof(ShowClearButton), true);

    public string SearchText
    {
        get => GetValue(SearchTextProperty);
        set => SetValue(SearchTextProperty, value);
    }

    public string SearchWatermark
    {
        get => GetValue(SearchWatermarkProperty);
        set => SetValue(SearchWatermarkProperty, value);
    }

    public ICommand? SearchCommand
    {
        get => GetValue(SearchCommandProperty);
        set => SetValue(SearchCommandProperty, value);
    }

    public ICommand? ClearCommand
    {
        get => GetValue(ClearCommandProperty);
        set => SetValue(ClearCommandProperty, value);
    }

    public object? Filters
    {
        get => GetValue(FiltersProperty);
        set => SetValue(FiltersProperty, value);
    }

    public bool ShowClearButton
    {
        get => GetValue(ShowClearButtonProperty);
        set => SetValue(ShowClearButtonProperty, value);
    }

    public FilterBar()
    {
        InitializeComponent();
        UpdateClearVisibility();
        UpdateResponsiveLayout();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ShowClearButtonProperty)
        {
            UpdateClearVisibility();
        }

        // Responsivo: bajo 880px la barra apila buscar, filtros y botones.
        if (change.Property == BoundsProperty)
        {
            UpdateResponsiveLayout();
        }
    }

    private void UpdateClearVisibility()
    {
        var clear = this.FindControl<Button>("ClearButton");
        if (clear is not null)
        {
            clear.IsVisible = ShowClearButton;
        }

    }

    private bool? _isNarrow;

    private void UpdateResponsiveLayout()
    {
        var grid = this.FindControl<Grid>("BarLayout");
        var filters = this.FindControl<ScrollViewer>("FiltersHost");
        var actions = this.FindControl<StackPanel>("ActionsHost");
        if (grid is null || filters is null || actions is null) return;
        var narrow = Bounds.Width < 880;
        if (_isNarrow == narrow) return;
        _isNarrow = narrow;
        PseudoClasses.Set(":narrow", narrow);
        grid.ColumnDefinitions = new ColumnDefinitions(narrow ? "*" : "*,Auto,Auto");
        grid.RowDefinitions = new RowDefinitions(narrow ? "Auto,Auto,Auto" : "Auto");
        Grid.SetColumn(filters, narrow ? 0 : 1);
        Grid.SetRow(filters, narrow ? 1 : 0);
        Grid.SetColumn(actions, narrow ? 0 : 2);
        Grid.SetRow(actions, narrow ? 2 : 0);
    }
}
