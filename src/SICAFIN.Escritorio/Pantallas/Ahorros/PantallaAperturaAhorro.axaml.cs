using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista del padrón de cuentas de ahorro.</summary>
public sealed partial class PantallaAperturaAhorro : UserControl
{
    public PantallaAperturaAhorro() => InitializeComponent();

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (DataContext is PantallaAperturaAhorroViewModel modelo)
        {
            modelo.CancelarListado();
        }

        base.OnDetachedFromVisualTree(e);
    }

    private void AbrirOperacionesDesdeFila(object? sender, TappedEventArgs e)
    {
        if (DataContext is PantallaAperturaAhorroViewModel modelo && sender is Control { DataContext: FilaCuentaAhorroPadron fila }
            && e.Source is Visual origen && origen is not Button && origen.FindAncestorOfType<Button>() is null)
        {
            e.Handled = true;
            modelo.AbrirOperacionesCommand.Execute(fila);
        }
    }
}
