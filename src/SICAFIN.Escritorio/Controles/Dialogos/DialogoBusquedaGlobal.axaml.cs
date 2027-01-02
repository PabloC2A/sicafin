using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace SICAFIN.Escritorio.Controles.Dialogos;

/// <summary>Superficie de búsqueda con navegación por teclado.</summary>
public sealed partial class DialogoBusquedaGlobal : UserControl
{
    public DialogoBusquedaGlobal() => InitializeComponent();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        AddHandler(KeyDownEvent, AlPulsarTecla, RoutingStrategies.Tunnel);
        ListaResultados.Tapped += AlTocarResultado;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        RemoveHandler(KeyDownEvent, AlPulsarTecla);
        ListaResultados.Tapped -= AlTocarResultado;
        base.OnDetachedFromVisualTree(e);
    }

    private void AlPulsarTecla(object? sender, KeyEventArgs e)
    {
        if (DataContext is not BusquedaGlobalViewModel vm || e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }
        var cantidad = vm.Resultados.Count;
        if (cantidad == 0)
        {
            return;
        }

        if (e.Key is Key.Down or Key.Up)
        {
            var actual = ListaResultados.SelectedIndex;
            ListaResultados.SelectedIndex = e.Key == Key.Down
                ? (actual + 1) % cantidad
                : actual <= 0 ? cantidad - 1 : actual - 1;
            if (ListaResultados.SelectedItem is { } seleccionado)
            {
                ListaResultados.ScrollIntoView(seleccionado);
            }
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            if (e.Source is Visual visual && (visual is Button || visual.FindAncestorOfType<Button>() is not null))
            {
                return;
            }
            var resultado = ListaResultados.SelectedItem as ResultadoBusquedaGlobal ?? vm.Resultados[0];
            vm.ElegirCommand.Execute(resultado);
            e.Handled = true;
        }
    }

    private void AlTocarResultado(object? sender, TappedEventArgs e)
    {
        if (DataContext is not BusquedaGlobalViewModel vm || e.Source is not Visual origen)
        {
            return;
        }

        var item = origen as ListBoxItem ?? origen.FindAncestorOfType<ListBoxItem>();
        if (item?.DataContext is ResultadoBusquedaGlobal resultado)
        {
            vm.ElegirCommand.Execute(resultado);
        }
    }
}
