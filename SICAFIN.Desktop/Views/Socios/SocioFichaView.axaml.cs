using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace SICAFIN.Desktop.Views.Socios;

public sealed partial class SocioFichaView : UserControl
{
    public SocioFichaView()
    {
        InitializeComponent();
    }
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Dispatcher.UIThread.Post(PropagarMenus, DispatcherPriority.Loaded);
    }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == DataContextProperty)
            Dispatcher.UIThread.Post(PropagarMenus, DispatcherPriority.Loaded);
    }
    private void PropagarMenus()
    {
        foreach (var button in this.GetVisualDescendants().OfType<Button>())
            if (button.Flyout is MenuFlyout menu)
                foreach (var item in menu.Items.OfType<Control>()) item.DataContext = DataContext;
    }
}
