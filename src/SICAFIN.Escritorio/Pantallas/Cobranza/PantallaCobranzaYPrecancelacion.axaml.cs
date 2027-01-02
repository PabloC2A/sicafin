using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista para cartera en mora, gestión de cobranza, diferimiento y precancelación.</summary>
public sealed partial class PantallaCobranzaYPrecancelacion : UserControl
{
    public PantallaCobranzaYPrecancelacion() => InitializeComponent();

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        (DataContext as PantallaCobranzaYPrecancelacionViewModel)?.AlDesmontarVista();
        base.OnDetachedFromVisualTree(e);
    }
}
