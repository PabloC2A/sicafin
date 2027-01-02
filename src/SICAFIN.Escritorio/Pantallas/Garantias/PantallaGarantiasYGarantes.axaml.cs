using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista para registrar, revaluar y liberar garantías reales y garantes solidarios.</summary>
public sealed partial class PantallaGarantiasYGarantes : UserControl
{
    public PantallaGarantiasYGarantes() => InitializeComponent();

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        (DataContext as PantallaGarantiasYGarantesViewModel)?.AlDesmontarVista();
        base.OnDetachedFromVisualTree(e);
    }
}
