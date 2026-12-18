using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de presupuesto anual, reformas y seguimiento de ejecución.</summary>
public sealed partial class PantallaPresupuesto : UserControl
{
    public PantallaPresupuesto() => InitializeComponent();

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        (DataContext as PantallaPresupuestoViewModel)?.AlDesmontarVista();
        base.OnDetachedFromVisualTree(e);
    }
}
