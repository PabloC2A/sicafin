using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace SICAFIN.Desktop.Controls.Forms;

/// <summary>
/// Caja de búsqueda reutilizable (equivale a shared/search-tool de Mifos).
/// Enter o botón lupa → SearchCommand. Botón X → limpia y ejecuta ClearCommand
/// (o SearchCommand como fallback para refrescar el listado).
/// </summary>
public sealed partial class SearchBox : UserControl
{
    public static readonly StyledProperty<string> SearchTextProperty =
        AvaloniaProperty.Register<SearchBox, string>(nameof(SearchText), string.Empty);

    public static readonly StyledProperty<string> WatermarkProperty =
        AvaloniaProperty.Register<SearchBox, string>(nameof(Watermark), "Buscar...");

    public static readonly StyledProperty<ICommand?> SearchCommandProperty =
        AvaloniaProperty.Register<SearchBox, ICommand?>(nameof(SearchCommand));

    public static readonly StyledProperty<ICommand?> ClearCommandProperty =
        AvaloniaProperty.Register<SearchBox, ICommand?>(nameof(ClearCommand));

    public string SearchText
    {
        get => GetValue(SearchTextProperty);
        set => SetValue(SearchTextProperty, value);
    }

    public string Watermark
    {
        get => GetValue(WatermarkProperty);
        set => SetValue(WatermarkProperty, value);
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

    public SearchBox()
    {
        InitializeComponent();
        UpdateClearVisibility();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SearchTextProperty)
        {
            UpdateClearVisibility();
        }
    }

    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        var input = this.FindControl<TextBox>("SearchInput");
        if (input is not null)
        {
            input.KeyDown -= OnInputKeyDown;
            input.KeyDown += OnInputKeyDown;
        }

        var clear = this.FindControl<Button>("ClearButton");
        if (clear is not null)
        {
            clear.Click -= OnClearClick;
            clear.Click += OnClearClick;
        }
    }

    private void OnInputKeyDown(object? sender, Avalonia.Input.KeyEventArgs e)
    {
        if (e.Key == Avalonia.Input.Key.Enter && SearchCommand?.CanExecute(SearchText) == true)
        {
            SearchCommand.Execute(SearchText);
            e.Handled = true;
        }
    }

    private void OnClearClick(object? sender, RoutedEventArgs e)
    {
        SearchText = string.Empty;
        if (ClearCommand?.CanExecute(null) == true)
        {
            ClearCommand.Execute(null);
        }
        else if (SearchCommand?.CanExecute(SearchText) == true)
        {
            SearchCommand.Execute(SearchText);
        }
    }

    private void UpdateClearVisibility()
    {
        var clear = this.FindControl<Button>("ClearButton");
        if (clear is not null)
        {
            clear.IsVisible = !string.IsNullOrEmpty(SearchText);
        }
    }
}
