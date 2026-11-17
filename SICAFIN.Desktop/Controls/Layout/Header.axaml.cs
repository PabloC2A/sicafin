using System.ComponentModel;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.VisualTree;
using SICAFIN.Desktop.Shell;

namespace SICAFIN.Desktop.Controls.Layout;

public sealed partial class Header : UserControl
{
    private static readonly string[] BotonesMenu =
        ["MenuInstitucion", "MenuContabilidad", "MenuReportes", "MenuAdministracion", "MenuMiCuenta"];

    public Header()
    {
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }

    private MainShellViewModel? _shell;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        VincularMenu();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_shell is not null) _shell.PropertyChanged -= CambiarAccesos;
        _shell = null;
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == DataContextProperty && this.IsAttachedToVisualTree()) VincularMenu();
    }

    private void VincularMenu()
    {
        if (_shell is not null) _shell.PropertyChanged -= CambiarAccesos;
        _shell = DataContext as MainShellViewModel;
        if (_shell is not null) _shell.PropertyChanged += CambiarAccesos;
        ActualizarMenu();
    }

    private void CambiarAccesos(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainShellViewModel.VersionMenu)) ActualizarMenu();
    }

    private void ActualizarMenu()
    {
        foreach (var nombre in BotonesMenu)
        {
            if (this.FindControl<Button>(nombre) is not { Flyout: MenuFlyout flyout } boton) continue;
            var visible = false;
            foreach (var item in flyout.Items.OfType<MenuItem>())
                visible |= ActualizarOpcion(item);
            boton.IsVisible = visible && (boton.Tag is not string ruta || _shell?.PuedeNavegarA(ruta) == true);
        }
    }

    private bool ActualizarOpcion(MenuItem item)
    {
        item.DataContext = DataContext;
        var hijos = item.Items.OfType<MenuItem>().ToArray();
        if (hijos.Length == 0)
        {
            item.IsVisible = item.CommandParameter is not string ruta || _shell?.PuedeNavegarA(ruta) == true;
            return item.IsVisible;
        }

        var visible = false;
        foreach (var hijo in hijos)
            visible |= ActualizarOpcion(hijo);
        item.IsVisible = visible;
        return visible;
    }
}
