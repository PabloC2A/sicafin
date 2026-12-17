using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista del padrón de socios.</summary>
public sealed partial class PantallaSocios : UserControl
{
    public PantallaSocios() => InitializeComponent();

    private void AbrirFichaDesdeFila(object? sender, TappedEventArgs e)
    {
        if (DataContext is PantallaSociosViewModel modelo && sender is Control { DataContext: FilaPadronSocio fila }
            && e.Source is Visual origen && origen is not Button && origen.FindAncestorOfType<Button>() is null
            && modelo.AbrirFichaPadronCommand.CanExecute(fila))
        {
            e.Handled = true;
            modelo.AbrirFichaPadronCommand.Execute(fila);
        }
    }
}
