using Avalonia.Controls;

namespace SICAFIN.Desktop.Views.Ventanilla;

public sealed partial class VentanillaView : UserControl
{
    public VentanillaView()
    {
        InitializeComponent();
        Loaded += (_, _) => TipoMovimientoInput.Focus();
    }
}
