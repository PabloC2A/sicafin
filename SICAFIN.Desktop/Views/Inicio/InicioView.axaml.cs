using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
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

        if (change.Property == BoundsProperty)
        {
            var ancho = Bounds.Width;
            if (ancho <= 0) return;
            AjustarTarjetas("KpiGrid", ancho >= 1200 ? 6 : ancho >= 850 ? 3 : ancho >= 500 ? 2 : 1, 12);
            AjustarTarjetas("DetailKpiGrid", ancho >= 1050 ? 4 : ancho >= 500 ? 2 : 1, 12);
            AjustarTarjetas("FlowKpiGrid", ancho >= 1150 || (ancho >= 600 && ancho < 850) ? 3 : ancho >= 400 ? 2 : 1, 10);
            foreach (var nombre in new[] { "AnalisisGrid", "ComplementosGrid" })
                AjustarTarjetas(nombre, ancho >= 950 ? 3 : ancho >= 560 ? 2 : 1, 12);

            AjustarPar("PrincipalGrid", "SociosPanel", ancho);
            AjustarPar("OperacionGrid", "CarteraPanel", ancho);
            AjustarPar("FinanzasGrid", "MoraPanel", ancho);
        }
    }

    private void AjustarTarjetas(string nombre, int columnas, double espacio)
    {
        if (this.FindControl<UniformGrid>(nombre) is not { } grid) return;
        grid.Columns = columnas;
        var controles = grid.Children.Where(c => c.IsVisible).ToArray();
        for (var i = 0; i < controles.Length; i++)
        {
            var columna = i % columnas;
            var izquierda = espacio * columna / columnas;
            var derecha = espacio * (columnas - 1 - columna) / columnas;
            var abajo = i / columnas < (controles.Length - 1) / columnas ? espacio : 0;
            controles[i].Margin = new Thickness(izquierda, 0, derecha, abajo);
        }
    }

    private void AjustarPar(string nombreGrid, string nombreSegundo, double ancho)
    {
        if (this.FindControl<Grid>(nombreGrid) is not { } grid || this.FindControl<Control>(nombreSegundo) is not { } segundo) return;
        var apilado = ancho < 850;
        grid.ColumnDefinitions = new ColumnDefinitions(apilado ? "*" : "*,*");
        grid.RowDefinitions = new RowDefinitions(apilado ? "Auto,Auto" : "Auto");
        Grid.SetColumn(segundo, apilado ? 0 : 1);
        Grid.SetRow(segundo, apilado ? 1 : 0);
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
