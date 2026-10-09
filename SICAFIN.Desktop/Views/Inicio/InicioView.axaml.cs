using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace SICAFIN.Desktop.Views.Inicio;

public sealed partial class InicioView : UserControl
{
    public InicioView()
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
            PseudoClasses.Set(":compact", Bounds.Width < 600);
            if (this.FindControl<Grid>("WelcomeGrid") is { } welcome)
            {
                welcome.ColumnDefinitions = new ColumnDefinitions(Bounds.Width < 600 ? "*" : "*,Auto");
                welcome.RowDefinitions = new RowDefinitions(Bounds.Width < 600 ? "Auto,Auto" : "Auto");
            }
            if (this.FindControl<Grid>("ChartsGrid") is { } charts)
                charts.ColumnDefinitions = new ColumnDefinitions(Bounds.Width < 1000 ? "*" : "*,*");
        }
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
