using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista para registrar y consultar inversiones financieras institucionales.</summary>
public sealed partial class PantallaInversiones : UserControl
{
    public PantallaInversiones() => InitializeComponent();

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        (DataContext as PantallaInversionesViewModel)?.AlDesmontarVista();
        base.OnDetachedFromVisualTree(e);
    }
}
