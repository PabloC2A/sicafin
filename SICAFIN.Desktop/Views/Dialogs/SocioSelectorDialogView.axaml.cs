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
    private void ClearSearchClicked(object? sender, RoutedEventArgs e)
    {
        if (DataContext is SocioSelectorDialogViewModel vm) vm.SearchText = string.Empty;
        this.FindControl<TextBox>("SearchInput")?.Focus();
    }
    private void PaginaClicked(object? sender, RoutedEventArgs e)
    {
        // El botón puede deshabilitarse al alcanzar un extremo de la lista.
        if (sender is Button { IsFocused: true }) this.FindControl<TextBox>("SearchInput")?.Focus();
    }
    private void SocioDoubleTapped(object? sender, TappedEventArgs e)
    {
        // El botón conserva su activación propia; no se procesa además como doble clic de fila.
        if (e.Source is Control source && (source is Button || source.GetVisualAncestors().OfType<Button>().Any())) return;
        if (sender is Control { DataContext: SocioOperativoDto socio } && DataContext is SocioSelectorDialogViewModel vm
            && vm.SeleccionarCommand.CanExecute(socio))
        {
            vm.SeleccionarCommand.Execute(socio);
            e.Handled = true;
        }
    }
    private void SeleccionarConEnter(object? sender, KeyEventArgs e)
    {
        if (e.Handled || e.KeyModifiers != KeyModifiers.None) return;
        var search = this.FindControl<TextBox>("SearchInput");
        if (e.Source is Control input && search is not null
            && (ReferenceEquals(input, search) || input.GetVisualAncestors().Contains(search))
            && e.Key is Key.Down or Key.Enter
            && DataContext is SocioSelectorDialogViewModel { IsBusy: false } searchVm)
        {
            var list = this.FindControl<ListBox>("SocioResults");
            if (list is not null && searchVm.DisplayedItems.Count > 0)
            {
                list.SelectedIndex = 0;
                list.Focus();
                list.ContainerFromIndex(0)?.Focus();
                e.Handled = true;
            }
            return;
        }
        if (e.Key != Key.Enter) return;
        if (e.Source is Control source && (source is Button || source.GetVisualAncestors().OfType<Button>().Any())) return;
        var results = this.FindControl<ListBox>("SocioResults");
        if (e.Source is Control origin && results is { SelectedItem: SocioOperativoDto socio }
            && (ReferenceEquals(origin, results) || origin.GetVisualAncestors().Contains(results))
            && DataContext is SocioSelectorDialogViewModel vm && vm.SeleccionarCommand.CanExecute(socio))
        {
            vm.SeleccionarCommand.Execute(socio);
            e.Handled = true;
        }
    }
}
