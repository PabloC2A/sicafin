using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace SICAFIN.Desktop.Views.Socios;

public sealed partial class SociosListView : UserControl
{
    public SociosListView()
    {
        InitializeComponent();
    }

    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        AjustarResumen();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BoundsProperty) AjustarResumen();
    }

    private void AjustarResumen()
    {
        if (Bounds.Width <= 0 || this.FindControl<UniformGrid>("ResumenGrid") is not { } grid) return;
        var columnas = Bounds.Width >= 680 ? 4 : Bounds.Width >= 320 ? 2 : 1;
        grid.Columns = columnas;
        for (var i = 0; i < grid.Children.Count; i++)
        {
            if (grid.Children[i] is not Border indicador) continue;
            var separadorDerecho = i % columnas < columnas - 1 && i < grid.Children.Count - 1 ? 1 : 0;
            var separadorInferior = i / columnas < (grid.Children.Count - 1) / columnas ? 1 : 0;
            indicador.BorderThickness = new Thickness(0, 0, separadorDerecho, separadorInferior);
        }
    }

    /// <summary>Doble clic en una fila abre su ficha (un clic solo selecciona).</summary>
    private void AlDobleClicFila(object? sender, TappedEventArgs e)
    {
        if (e.Source is Control { DataContext: Application.Clientes.Dtos.ClienteDto socio }
            && DataContext is ViewModels.Socios.SociosListViewModel vm
            && vm.Seleccionado?.Id == socio.Id
            && vm.VerFichaCommand.CanExecute(null))
        {
            vm.VerFichaCommand.Execute(null);
        }
    }
}
