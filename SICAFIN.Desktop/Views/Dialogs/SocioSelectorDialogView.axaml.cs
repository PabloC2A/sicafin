using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Avalonia.Interactivity;
using System.Linq;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Desktop.ViewModels.Dialogs;
namespace SICAFIN.Desktop.Views.Dialogs;
public sealed partial class SocioSelectorDialogView : UserControl
{
    public SocioSelectorDialogView()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, SeleccionarConEnter, RoutingStrategies.Tunnel);
    }
    private void SocioDoubleTapped(object? sender, TappedEventArgs e)
    {
        // El botón conserva su activación propia; no se procesa además como doble clic de fila.
        if (e.Source is Control source && (source is Button || source.GetVisualAncestors().OfType<Button>().Any())) return;
        if (sender is Control { DataContext: ClienteDto socio } && DataContext is SocioSelectorDialogViewModel vm
            && vm.SeleccionarCommand.CanExecute(socio))
        {
            vm.SeleccionarCommand.Execute(socio);
            e.Handled = true;
        }
    }
    private void SeleccionarConEnter(object? sender, KeyEventArgs e)
    {
        if (e.Handled || e.Key != Key.Enter || e.KeyModifiers != KeyModifiers.None) return;
        if (e.Source is Control source && (source is Button || source.GetVisualAncestors().OfType<Button>().Any())) return;
        var results = this.FindControl<ListBox>("SocioResults");
        if (e.Source is Control origin && results is { SelectedItem: ClienteDto socio }
            && (ReferenceEquals(origin, results) || origin.GetVisualAncestors().Contains(results))
            && DataContext is SocioSelectorDialogViewModel vm && vm.SeleccionarCommand.CanExecute(socio))
        {
            vm.SeleccionarCommand.Execute(socio);
            e.Handled = true;
        }
    }
}
