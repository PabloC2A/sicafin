using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de emisión, firma y reemplazo de estados financieros reglamentarios.</summary>
public sealed partial class PantallaEstadosFinancieros : UserControl
{
    public PantallaEstadosFinancieros() => InitializeComponent();

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (DataContext is PantallaEstadosFinancierosViewModel modelo)
        {
            modelo.CancelarConfirmacion();
            modelo.CancelarConsultaEmisiones();
        }
        base.OnDetachedFromVisualTree(e);
    }
}
