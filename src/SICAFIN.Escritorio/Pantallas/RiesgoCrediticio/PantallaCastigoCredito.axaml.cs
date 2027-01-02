using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de castigo de créditos en categoría E con provisión del 100 %.</summary>
public sealed partial class PantallaCastigoCredito : UserControl
{
    public PantallaCastigoCredito() => InitializeComponent();

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        (DataContext as PantallaCastigoCreditoViewModel)?.AlDesmontarVista();
        base.OnDetachedFromVisualTree(e);
    }
}
