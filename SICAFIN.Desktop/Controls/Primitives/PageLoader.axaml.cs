using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Desktop.Controls.Primitives;

public partial class PageLoader : UserControl
{
    public static readonly StyledProperty<string> MessageProperty =
        AvaloniaProperty.Register<PageLoader, string>(nameof(Message), "Cargando...");

    public string Message
    {
        get => GetValue(MessageProperty);
        set => SetValue(MessageProperty, value);
    }

    public PageLoader()
    {
        InitializeComponent();
    }
}
