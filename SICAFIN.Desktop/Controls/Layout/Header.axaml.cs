using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace SICAFIN.Desktop.Controls.Layout;

public partial class Header : UserControl
{
    public Header()
    {
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }
}