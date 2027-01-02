using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

public partial class DialogoCuentaInstitucional : UserControl
{
    public DialogoCuentaInstitucional() => InitializeComponent();

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (DataContext is FormularioCuentaInstitucional formulario)
        {
            formulario.Pantalla.InvalidarBusquedas();
        }

        base.OnDetachedFromVisualTree(e);
    }
}
