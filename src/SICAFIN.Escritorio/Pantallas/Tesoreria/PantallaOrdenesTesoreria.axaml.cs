using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de órdenes de pago y órdenes de ingreso en efectivo.</summary>
public sealed partial class PantallaOrdenesTesoreria : UserControl
{
    public PantallaOrdenesTesoreria() => InitializeComponent();

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        (DataContext as PantallaOrdenesTesoreriaViewModel)?.AlDesmontarVista();
        base.OnDetachedFromVisualTree(e);
    }
}
