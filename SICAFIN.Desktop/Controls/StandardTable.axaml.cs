using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Desktop.Controls;

public sealed partial class StandardTable : UserControl
{
    public static readonly StyledProperty<object?> HeaderProperty =
        AvaloniaProperty.Register<StandardTable, object?>(nameof(Header));

    public static readonly StyledProperty<object?> RowsProperty =
        AvaloniaProperty.Register<StandardTable, object?>(nameof(Rows));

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

    public StandardTable()
    {
        InitializeComponent();
    }
}
