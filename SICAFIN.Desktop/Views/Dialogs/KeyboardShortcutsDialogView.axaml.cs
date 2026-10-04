using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using SICAFIN.Desktop.ViewModels.Dialogs;
namespace SICAFIN.Desktop.Views.Dialogs;
public sealed partial class KeyboardShortcutsDialogView : UserControl
{
    public KeyboardShortcutsDialogView()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, CaptureGesture, RoutingStrategies.Tunnel);
    }
    private void CaptureGesture(object? sender, KeyEventArgs e)
    {
        if (DataContext is KeyboardShortcutsDialogViewModel { RecordingItem: not null } vm)
        { vm.Capture(e.Key,e.KeyModifiers); e.Handled = true; }
    }
}