using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using SICAFIN.Desktop.Controls.Forms;
using SICAFIN.Desktop.ViewModels.Dialogs;

namespace SICAFIN.Desktop.Views.Dialogs;

public sealed partial class BusquedaGlobalView : UserControl
{
    public BusquedaGlobalView()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, AlPresionarTecla, RoutingStrategies.Tunnel);
    }

    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        this.GetVisualDescendants().OfType<SearchBox>().FirstOrDefault()?.FindControl<TextBox>("SearchInput")?.Focus();
    }

    private void AlPresionarTecla(object? sender, KeyEventArgs e)
    {
        if (DataContext is not BusquedaGlobalViewModel vm) return;
        if (e.Key == Key.Escape)
        {
            vm.CerrarCommand.Execute(null);
            e.Handled = true;
            return;
        }
        if (vm.BusquedaEnCurso || e.Key is not (Key.Down or Key.Up or Key.Enter)) return;
        var opciones = this.GetVisualDescendants().OfType<Button>()
            .Where(b => b.IsEffectivelyVisible && b.DataContext is ResultadoBusqueda && b.IsEnabled).ToArray();
        if (opciones.Length == 0) return;
        var indice = System.Array.FindIndex(opciones, b => b.IsFocused);
        if (e.Key == Key.Enter)
        {
            // Enter conserva la acción de Cerrar/Limpiar cuando esos botones tienen el foco.
            if (indice < 0 && TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is not TextBox) return;
            vm.ElegirCommand.Execute(opciones[System.Math.Max(0, indice)].DataContext);
        }
        else
        {
            var siguiente = e.Key == Key.Down ? System.Math.Min(indice + 1, opciones.Length - 1) : System.Math.Max(0, indice - 1);
            opciones[siguiente].Focus();
        }
        e.Handled = true;
    }
}
