using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using SICAFIN.Desktop.ViewModels.Dialogs;
namespace SICAFIN.Desktop.Views.Dialogs;
public sealed partial class AtajosTecladoDialogView : UserControl
{
    public AtajosTecladoDialogView()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, CapturarGesto, RoutingStrategies.Tunnel);
    }
    private void CapturarGesto(object? sender, KeyEventArgs e)
    {
        if (DataContext is AtajosTecladoDialogViewModel { ElementoEnCaptura: not null } vm)
        { vm.CapturarGesto(e.Key,e.KeyModifiers); e.Handled = true; }
    }
}
