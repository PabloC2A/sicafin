using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace SICAFIN.Desktop.Views.Home;

public sealed partial class HomeView : UserControl
{
    public HomeView()
    {
        InitializeComponent();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        // Responsivo: bajo 1000px los KPIs pasan de 4 a 2 columnas.
        if (change.Property == BoundsProperty)
        {
            PseudoClasses.Set(":narrow", Bounds.Width < 1000);
            if (this.FindControl<Grid>("ChartsGrid") is { } charts)
                charts.ColumnDefinitions = new ColumnDefinitions(Bounds.Width < 1000 ? "*" : "*,*");
        }
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
