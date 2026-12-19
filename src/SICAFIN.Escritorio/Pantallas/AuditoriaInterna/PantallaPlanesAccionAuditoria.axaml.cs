using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de planes de acción y seguimiento de auditoría interna.</summary>
public sealed partial class PantallaPlanesAccionAuditoria : UserControl
{
    public PantallaPlanesAccionAuditoria() => InitializeComponent();

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        (DataContext as PantallaPlanesAccionAuditoriaViewModel)?.AlDesmontarVista();
        base.OnDetachedFromVisualTree(e);
    }
}
