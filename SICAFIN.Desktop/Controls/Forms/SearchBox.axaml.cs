using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using SICAFIN.Desktop.Presentation.Validation;

namespace SICAFIN.Desktop.Controls.Forms;

/// <summary>
/// Caja de búsqueda reutilizable (equivale a shared/search-tool de Mifos).
/// Enter ejecuta SearchCommand en ambos modos; el filtrado automático mientras se escribe se delega al consumidor.
/// Botón X limpia y ejecuta ClearCommand una sola vez
/// (o SearchCommand como fallback para refrescar el listado).
/// </summary>
public sealed partial class SearchBox : UserControl
{
    public static readonly StyledProperty<string> SearchTextProperty =
        AvaloniaProperty.Register<SearchBox, string>(nameof(SearchText), string.Empty);

    public static readonly StyledProperty<string> WatermarkProperty =
        AvaloniaProperty.Register<SearchBox, string>(nameof(Watermark), "Buscar...");

    public static readonly StyledProperty<int> MaxLengthProperty =
        AvaloniaProperty.Register<SearchBox, int>(nameof(MaxLength), LimitesEntradaBusquedaUi.TextoLibre);

    public static readonly StyledProperty<ICommand?> SearchCommandProperty =
        AvaloniaProperty.Register<SearchBox, ICommand?>(nameof(SearchCommand));

    public static readonly StyledProperty<ICommand?> ClearCommandProperty =
        AvaloniaProperty.Register<SearchBox, ICommand?>(nameof(ClearCommand));

    public static readonly StyledProperty<SearchMode> ModeProperty = AvaloniaProperty.Register<SearchBox, SearchMode>(nameof(Mode), SearchMode.Explicit);
    public static readonly StyledProperty<bool> ShowSearchButtonProperty = AvaloniaProperty.Register<SearchBox, bool>(nameof(ShowSearchButton), true);
    public static readonly StyledProperty<bool> ShowClearButtonProperty = AvaloniaProperty.Register<SearchBox, bool>(nameof(ShowClearButton), true);
    public SearchMode Mode { get => GetValue(ModeProperty); set => SetValue(ModeProperty, value); }
    public bool ShowSearchButton { get => GetValue(ShowSearchButtonProperty); set => SetValue(ShowSearchButtonProperty, value); }
    public bool ShowClearButton { get => GetValue(ShowClearButtonProperty); set => SetValue(ShowClearButtonProperty, value); }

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

    public int MaxLength
    {
        get => GetValue(MaxLengthProperty);
        set => SetValue(MaxLengthProperty, value);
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
        if (change.Property == SearchTextProperty || change.Property == ModeProperty || change.Property == ShowSearchButtonProperty || change.Property == ShowClearButtonProperty || change.Property == SearchCommandProperty)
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
        else if (Mode == SearchMode.Explicit && SearchCommand?.CanExecute(SearchText) == true)
        {
            SearchCommand.Execute(SearchText);
        }
    }

    private void UpdateClearVisibility()
    {
        if (this.FindControl<Button>("SearchButton") is { } search) search.IsVisible = Mode == SearchMode.Explicit && ShowSearchButton && SearchCommand is not null;
        var clear = this.FindControl<Button>("ClearButton");
        if (clear is not null)
        {
            clear.IsVisible = ShowClearButton && !string.IsNullOrEmpty(SearchText);
        }
    }
}
