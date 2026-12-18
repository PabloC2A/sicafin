using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de consulta de créditos y solicitudes.</summary>
public sealed partial class PantallaListadoCredito : UserControl
{
    public PantallaListadoCredito() => InitializeComponent();

    private void AlAbrirFila(object? sender, TappedEventArgs e)
    {
        if (!EsOrigenDeBoton(e.Source) && sender is Control { DataContext: FilaListadoCredito fila } && DataContext is PantallaListadoCreditoViewModel modelo)
        {
            modelo.AbrirFila(fila);
            e.Handled = true;
        }
    }

    private void AlPresionarFila(object? sender, KeyEventArgs e)
    {
        if (!e.Handled && e.Key == Key.Enter && !EsOrigenDeBoton(e.Source)
            && sender is ListBox { SelectedItem: FilaListadoCredito fila } && DataContext is PantallaListadoCreditoViewModel modelo)
        {
            modelo.AbrirFila(fila);
            e.Handled = true;
        }
    }
    private static bool EsOrigenDeBoton(object? origen) =>
        origen is Button || origen is Avalonia.Visual visual && visual.FindAncestorOfType<Button>() is not null;
}
