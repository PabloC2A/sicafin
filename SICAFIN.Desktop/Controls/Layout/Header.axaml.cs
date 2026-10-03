using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace SICAFIN.Desktop.Controls.Layout;

public sealed partial class Header : UserControl
{
    public Header()
    {
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Dispatcher.UIThread.Post(PropagarDataContext, DispatcherPriority.Loaded);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == DataContextProperty)
            Dispatcher.UIThread.Post(PropagarDataContext, DispatcherPriority.Loaded);
    }

    /// <summary>
    /// Los items del MenuFlyout no heredan el DataContext del botón anfitrión;
    /// se propaga para que resuelvan sus comandos.
    /// </summary>
    private void PropagarDataContext()
    {
        foreach (var boton in this.GetVisualDescendants().OfType<Button>())
        {
            if (boton.Flyout is not MenuFlyout flyout)
                continue;

            foreach (var item in flyout.Items.OfType<Control>())
                item.DataContext = DataContext;
        }
    }
}