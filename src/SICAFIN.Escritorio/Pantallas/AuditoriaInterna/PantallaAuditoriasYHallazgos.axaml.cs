using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de auditorías internas y hallazgos.</summary>
public sealed partial class PantallaAuditoriasYHallazgos : UserControl
{
    public PantallaAuditoriasYHallazgos() => InitializeComponent();

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        (DataContext as PantallaAuditoriasYHallazgosViewModel)?.AlDesmontarVista();
        base.OnDetachedFromVisualTree(e);
    }
}
