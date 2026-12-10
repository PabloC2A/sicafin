using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Material.Icons;
using SICAFIN.Escritorio.Controles.Primitivos;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;

namespace SICAFIN.Escritorio.Controles.Diseno;

/// <summary>Barra superior institucional de la ventana principal con accesos por módulo.</summary>
public sealed partial class BarraSuperior : UserControl
{
    private MainWindowViewModel? _modelo;
    private bool _adjunto;

    /// <summary>Evento emitido cuando el usuario abre el diálogo «Acerca de SICAFIN».</summary>
    public event EventHandler? AcercaDeSolicitado;

    /// <summary>Inicializa la barra superior.</summary>
    public BarraSuperior() => InitializeComponent();

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _adjunto = true;
        VincularModelo();
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _adjunto = false;
        if (_modelo is not null)
        {
            _modelo.PropertyChanged -= AlCambiarPropiedadModelo;
        }

        _modelo = null;
        base.OnDetachedFromVisualTree(e);
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == DataContextProperty && _adjunto)
        {
            VincularModelo();
        }
    }

    private void AlSolicitarAcercaDe(object? sender, RoutedEventArgs e) =>
        AcercaDeSolicitado?.Invoke(this, EventArgs.Empty);

    private void VincularModelo()
    {
        if (_modelo is not null)
        {
            _modelo.PropertyChanged -= AlCambiarPropiedadModelo;
        }

        _modelo = DataContext as MainWindowViewModel;
        if (_modelo is not null)
        {
            _modelo.PropertyChanged += AlCambiarPropiedadModelo;
        }

        ActualizarMenus();
    }

    private void AlCambiarPropiedadModelo(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainWindowViewModel.VersionMenu) or nameof(MainWindowViewModel.Pantallas))
        {
            ActualizarMenus();
        }
    }

    private void ActualizarMenus()
    {
        if (_modelo is null)
        {
            LimpiarMenu("MenuInstitucion");
            LimpiarMenu("MenuContabilidad");
            LimpiarMenu("MenuReportes");
            LimpiarMenu("MenuAdministracion");
            return;
        }

        PoblarMenuInstitucion(_modelo);
        PoblarMenuContabilidad(_modelo);
        PoblarMenuReportes(_modelo);
        PoblarMenuAdministracion(_modelo);
    }

    private void LimpiarMenu(string nombreBoton)
    {
        if (this.FindControl<Button>(nombreBoton)?.Flyout is MenuFlyout flyout)
        {
            flyout.Items.Clear();
        }
    }

    private void PoblarMenuInstitucion(MainWindowViewModel modelo)
    {
        if (this.FindControl<Button>("MenuInstitucion")?.Flyout is not MenuFlyout flyout)
        {
            return;
        }

        flyout.Items.Clear();
        PoblarRamas(flyout, "Institución", modelo);
    }

    private void PoblarMenuContabilidad(MainWindowViewModel modelo)
    {
        if (this.FindControl<Button>("MenuContabilidad")?.Flyout is not MenuFlyout flyout)
        {
            return;
        }

        flyout.Items.Clear();
        PoblarRamas(flyout, "Contabilidad", modelo);
    }

    private void PoblarMenuReportes(MainWindowViewModel modelo)
    {
        if (this.FindControl<Button>("MenuReportes")?.Flyout is not MenuFlyout flyout)
        {
            return;
        }

        flyout.Items.Clear();
        var accesos = modelo.ObtenerAccesosSeccion("Reportes");
        if (accesos.Count == 0)
        {
            return;
        }

        flyout.Items.Add(new MenuItem
        {
            Header = EtiquetaMenu("Ver Reportes", MaterialIconKind.ViewDashboardOutline),
            Command = modelo.AbrirSeccionCommand,
            CommandParameter = "Reportes",
        });
        flyout.Items.Add(new Separator());
        foreach (var acceso in accesos)
        {
            flyout.Items.Add(CrearRama(acceso, modelo));
        }
    }

    private void PoblarMenuAdministracion(MainWindowViewModel modelo)
    {
        if (this.FindControl<Button>("MenuAdministracion")?.Flyout is not MenuFlyout flyout)
        {
            return;
        }

        flyout.Items.Clear();
        PoblarRamas(flyout, "Administración", modelo);
    }

    private static void PoblarRamas(MenuFlyout flyout, string seccion, MainWindowViewModel modelo)
    {
        foreach (var acceso in modelo.ObtenerAccesosSeccion(seccion))
        {
            flyout.Items.Add(CrearRama(acceso, modelo));
        }
    }

    private static MenuItem CrearRama(AccesoSeccion acceso, MainWindowViewModel modelo)
    {
        var item = new MenuItem { Header = EtiquetaMenu(acceso.Titulo, acceso.Icono) };
        var hijos = acceso.Pantalla is null ? modelo.ObtenerAccesosSeccion(acceso.Titulo) : [];
        if (hijos is [{ Pantalla: not null }] || hijos.Count == 0)
        {
            item.Command = acceso.Pantalla is null ? modelo.AbrirSeccionCommand : modelo.AbrirPantallaCommand;
            item.CommandParameter = acceso.Pantalla is null ? acceso.Titulo : acceso.Pantalla;
            return item;
        }

        item.Items.Add(new MenuItem
        {
            Header = EtiquetaMenu($"Ver {acceso.Titulo}", acceso.Icono),
            Command = modelo.AbrirSeccionCommand,
            CommandParameter = acceso.Titulo,
        });
        item.Items.Add(new Separator());
        foreach (var hijo in hijos)
        {
            item.Items.Add(CrearRama(hijo, modelo));
        }

        return item;
    }

    private static EtiquetaIcono EtiquetaMenu(string titulo, MaterialIconKind icono) =>
        new() { Texto = titulo, Icono = icono, TamanoIcono = 18, Separacion = 10, Negrita = false };
}
