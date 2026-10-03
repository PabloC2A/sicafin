using Avalonia.Controls;
using Avalonia.Input;

namespace SICAFIN.Desktop.Views.Socios;

public sealed partial class SociosListView : UserControl
{
    public SociosListView()
    {
        InitializeComponent();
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
