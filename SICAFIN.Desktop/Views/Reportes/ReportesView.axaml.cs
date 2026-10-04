using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Desktop.Views.Reportes;

public sealed partial class ReportesView : UserControl
{
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BoundsProperty)
            PseudoClasses.Set(":narrow", Bounds.Width < 680);
    }

    public ReportesView()
    {
        InitializeComponent();
    }
}
