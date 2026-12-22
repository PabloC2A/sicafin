using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de cuadre de auxiliares con la contabilidad.</summary>
public sealed partial class PantallaCuadreAuxiliares : UserControl
{
    public PantallaCuadreAuxiliares() => InitializeComponent();

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        (DataContext as PantallaCuadreAuxiliaresViewModel)?.AlDesmontarVista();
        base.OnDetachedFromVisualTree(e);
    }
}
