using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de entidades del Sistema Financiero Nacional y cuentas bancarias institucionales.</summary>
public sealed partial class PantallaEntidadesYCuentas : UserControl
{
    public PantallaEntidadesYCuentas() => InitializeComponent();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (DataContext is PantallaEntidadesYCuentasViewModel modelo)
        {
            modelo.ConectarBusquedas();
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (DataContext is PantallaEntidadesYCuentasViewModel modelo)
        {
            modelo.DesconectarBusquedas();
        }

        base.OnDetachedFromVisualTree(e);
    }
}
