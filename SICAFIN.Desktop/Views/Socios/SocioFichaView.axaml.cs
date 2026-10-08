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
        if (change.Property == BoundsProperty) AdaptarIdentidad();
        if (change.Property == DataContextProperty)
            Dispatcher.UIThread.Post(PropagarMenus, DispatcherPriority.Loaded);
    }
    private void AdaptarIdentidad()
    {
        var portrait = this.FindControl<Border>("SocioPortrait");
        var fields = this.FindControl<Controls.Layout.AdaptiveFieldsGrid>("SocioIdentityFields");
        var grid = this.FindControl<Grid>("SocioIdentityGrid");
        if (portrait is null || fields is null || grid is null) return;
        var estrecho = Bounds.Width > 0 && Bounds.Width < 650;
        grid.ColumnDefinitions = new ColumnDefinitions(estrecho ? "56,*,Auto" : "112,*,Auto");
        portrait.Width = estrecho ? 56 : 112; portrait.Height = estrecho ? 56 : 112;
        portrait.CornerRadius = new CornerRadius(portrait.Width / 2);
        if (this.FindControl<TextBlock>("SocioPortraitInitial") is { } initial) initial.FontSize = estrecho ? 24 : 40;
        Grid.SetRowSpan(portrait, estrecho ? 1 : 2);
        Grid.SetColumn(fields, estrecho ? 0 : 1); Grid.SetRow(fields, estrecho ? 2 : 1); Grid.SetColumnSpan(fields, estrecho ? 3 : 2);
    }
    private void PropagarMenus()
    {
        foreach (var button in this.GetVisualDescendants().OfType<Button>())
            if (button.Flyout is MenuFlyout menu)
                foreach (var item in menu.Items.OfType<Control>()) item.DataContext = DataContext;
    }
}
