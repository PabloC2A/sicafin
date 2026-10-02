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
            PseudoClasses.Set(":narrow", Bounds.Width < 880);
        }
    }

    private void UpdateClearVisibility()
    {
        var clear = this.FindControl<Button>("ClearButton");
        if (clear is not null)
        {
            clear.IsVisible = ShowClearButton;
        }

        var clearNarrow = this.FindControl<Button>("ClearButtonNarrow");
        if (clearNarrow is not null)
        {
            clearNarrow.IsVisible = ShowClearButton;
        }
    }
}
