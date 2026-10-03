using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace SICAFIN.Desktop.Controls.Navigation;

public sealed partial class ModuleLanding : UserControl
{
    public ModuleLanding()
    {
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BoundsProperty) PseudoClasses.Set(":narrow", Bounds.Width < 680);
    }
}
