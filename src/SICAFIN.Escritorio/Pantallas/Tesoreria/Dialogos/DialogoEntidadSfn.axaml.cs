using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

public partial class DialogoEntidadSfn : UserControl
{
    public DialogoEntidadSfn() => InitializeComponent();

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (DataContext is FormularioEntidadSfn formulario)
        {
            formulario.Pantalla.InvalidarBusquedas();
        }

        base.OnDetachedFromVisualTree(e);
    }
}
