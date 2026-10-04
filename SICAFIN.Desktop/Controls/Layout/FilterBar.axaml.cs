using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using SICAFIN.Desktop.Controls.Forms;

namespace SICAFIN.Desktop.Controls.Layout;

/// <summary>
/// Barra de listados con modo automático o consulta explícita y una única acción de limpiar.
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

    public static readonly StyledProperty<SearchMode> ModeProperty = AvaloniaProperty.Register<FilterBar, SearchMode>(nameof(Mode), SearchMode.Explicit);
    public static readonly StyledProperty<string> ApplyTextProperty = AvaloniaProperty.Register<FilterBar, string>(nameof(ApplyText), "Consultar");
    public static readonly StyledProperty<string> FilterHintProperty = AvaloniaProperty.Register<FilterBar, string>(nameof(FilterHint), string.Empty);
    public SearchMode Mode { get => GetValue(ModeProperty); set => SetValue(ModeProperty, value); }
    public string ApplyText { get => GetValue(ApplyTextProperty); set => SetValue(ApplyTextProperty, value); }
    public string FilterHint { get => GetValue(FilterHintProperty); set => SetValue(FilterHintProperty, value); }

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
        if (change.Property == ShowClearButtonProperty || change.Property == ModeProperty || change.Property == SearchCommandProperty || change.Property == ClearCommandProperty || change.Property == SearchTextProperty || change.Property == FiltersProperty || change.Property == FilterHintProperty)
        {
            UpdateClearVisibility();
            UpdateResponsiveLayout();
        }

        // En ancho reducido las opciones pasan debajo; buscar y limpiar conservan una fila.
        if (change.Property == BoundsProperty)
        {
            UpdateResponsiveLayout();
        }
    }

    private void UpdateClearVisibility()
    {
        if (this.FindControl<Button>("ApplyButton") is { } apply) apply.IsVisible = Mode == SearchMode.Explicit && SearchCommand is not null;
        if (this.FindControl<ScrollViewer>("FiltersHost") is { } filters) filters.IsVisible = Filters is not null;
        if (this.FindControl<TextBlock>("FilterStatus") is { } status)
        {
            var hint = string.IsNullOrWhiteSpace(FilterHint) ? Mode == SearchMode.Automatic ? "Filtrado automático en la lista cargada." : "Pulse Consultar para actualizar los resultados." : FilterHint;
            status.Text = string.IsNullOrWhiteSpace(SearchText) ? hint : $"Búsqueda: «{SearchText.Trim()}» · {hint}";
        }
        var clear = this.FindControl<Button>("ClearButton");
        if (clear is not null)
        {
            clear.IsVisible = ShowClearButton && ClearCommand is not null;
        }

    }

    private string? _layoutKey;

    private void UpdateResponsiveLayout()
    {
        var grid = this.FindControl<Grid>("BarLayout");
        var filters = this.FindControl<ScrollViewer>("FiltersHost");
        var actions = this.FindControl<StackPanel>("ActionsHost");
        if (grid is null || filters is null || actions is null) return;
        var hasFilters = Filters is not null;
        var narrow = hasFilters && Bounds.Width < 880;
        var key = $"{hasFilters}:{narrow}";
        if (_layoutKey == key) return;
        _layoutKey = key;
        PseudoClasses.Set(":narrow", narrow);
        grid.ColumnDefinitions = new ColumnDefinitions(!hasFilters || narrow ? "*,Auto" : "*,Auto,Auto");
        grid.RowDefinitions = new RowDefinitions(narrow ? "Auto,Auto" : "Auto");
        Grid.SetColumn(filters, narrow || !hasFilters ? 0 : 1);
        Grid.SetColumnSpan(filters, narrow ? 2 : 1);
        Grid.SetRow(filters, narrow ? 1 : 0);
        Grid.SetColumn(actions, narrow || !hasFilters ? 1 : 2);
        Grid.SetRow(actions, 0);
    }
}
