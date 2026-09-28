using Avalonia.Controls;

namespace SICAFIN.Desktop.Views.Ventanilla;

public sealed partial class VentanillaView : UserControl
{
    public VentanillaView()
    {
        InitializeComponent();
        // FindControl en el evento (no el campo generado): Loaded puede dispararse
        // sincrónicamente durante Load, antes de que se asigne el campo.
        Loaded += (_, _) => this.FindControl<Control>("TipoMovimientoInput")?.Focus();
    }
}
