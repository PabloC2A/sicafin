using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de movimientos bancarios y conciliación mensual de cuentas institucionales.</summary>
public sealed partial class PantallaConciliacionBancaria : UserControl
{
    public PantallaConciliacionBancaria() => InitializeComponent();

    protected override void OnDetachedFromVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        (DataContext as PantallaConciliacionBancariaViewModel)?.AlDesmontarVista();
        base.OnDetachedFromVisualTree(e);
    }
}
