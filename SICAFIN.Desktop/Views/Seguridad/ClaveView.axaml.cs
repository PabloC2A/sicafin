using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using SICAFIN.Desktop.Controls.Forms;
using SICAFIN.Desktop.ViewModels.Seguridad;

namespace SICAFIN.Desktop.Views.Seguridad;

public sealed partial class ClaveView : UserControl
{
    public ClaveView()
    {
        InitializeComponent();
        Loaded += (_, _) => this.FindControl<PasswordField>("campoActual")?.FocusInput();
        AddHandler(KeyDownEvent, AlPresionarTecla, RoutingStrategies.Bubble);
    }

    private void AlPresionarTecla(object? sender, KeyEventArgs e)
    {
        if (e.Handled || e.Key != Key.Enter || DataContext is not ClaveViewModel vm || vm.IsBusy) return;
        if (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is not TextBox) return;
        if (vm.CambiarClaveCommand.CanExecute(null)) vm.CambiarClaveCommand.Execute(null);
        e.Handled = true;
    }
}
