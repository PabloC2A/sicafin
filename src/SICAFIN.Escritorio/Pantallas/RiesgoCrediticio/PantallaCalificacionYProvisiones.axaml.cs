using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de calificación de cartera, otros activos de riesgo e informes trimestrales.</summary>
public sealed partial class PantallaCalificacionYProvisiones : UserControl
{
    public PantallaCalificacionYProvisiones() => InitializeComponent();

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        (DataContext as PantallaCalificacionYProvisionesViewModel)?.AlDesmontarVista();
        base.OnDetachedFromVisualTree(e);
    }
}
