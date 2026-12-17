using System.Collections.Concurrent;
using System.ComponentModel;
using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using FluentAvalonia.UI.Controls;
using Material.Icons;
using SICAFIN.Escritorio.Controles.Primitivos;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;

namespace SICAFIN.Escritorio.Controles.Diseno;

/// <summary>Barra superior institucional de la ventana principal con accesos por módulo.</summary>
public sealed partial class BarraSuperior : UserControl
{
    private const string ClaseElementoMenu = "menu-modulo-item";
    private static readonly ConcurrentDictionary<MaterialIconKind, Geometry> GeometriasMaterial = new();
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
            LimpiarMenu("MenuMiCuenta");
            return;
        }

        PoblarMenuInstitucion(_modelo);
        PoblarMenuContabilidad(_modelo);
        PoblarMenuReportes(_modelo);
        PoblarMenuAdministracion(_modelo);
        PoblarMenuCuenta(_modelo);
    }

    private FAMenuFlyout? ObtenerFlyout(string nombreBoton) =>
        this.FindControl<Button>(nombreBoton)?.Flyout as FAMenuFlyout;

    private void LimpiarMenu(string nombreBoton) => ObtenerFlyout(nombreBoton)?.Items.Clear();

    private void PoblarMenuInstitucion(MainWindowViewModel modelo)
    {
        if (ObtenerFlyout("MenuInstitucion") is not { } flyout)
        {
            return;
        }

        flyout.Items.Clear();
        PoblarRamas(flyout, "Institución", modelo);
    }

    private void PoblarMenuContabilidad(MainWindowViewModel modelo)
    {
        if (ObtenerFlyout("MenuContabilidad") is not { } flyout)
        {
            return;
        }

        flyout.Items.Clear();
        PoblarRamas(flyout, "Contabilidad", modelo);
    }

    private void PoblarMenuReportes(MainWindowViewModel modelo)
    {
        if (ObtenerFlyout("MenuReportes") is not { } flyout)
        {
            return;
        }

        flyout.Items.Clear();
        var accesos = modelo.ObtenerAccesosSeccion("Reportes");
        if (accesos.Count == 0)
        {
            return;
        }

        flyout.Items.Add(CrearItem("Ver Reportes", MaterialIconKind.ViewDashboardOutline,
            modelo.AbrirSeccionCommand, "Reportes"));
        flyout.Items.Add(new FAMenuFlyoutSeparator());
        foreach (var acceso in accesos)
        {
            flyout.Items.Add(CrearRama(acceso, modelo));
        }
    }

    private void PoblarMenuAdministracion(MainWindowViewModel modelo)
    {
        if (ObtenerFlyout("MenuAdministracion") is not { } flyout)
        {
            return;
        }

        flyout.Items.Clear();
        PoblarRamas(flyout, "Administración", modelo);
    }

    private void PoblarMenuCuenta(MainWindowViewModel modelo)
    {
        if (ObtenerFlyout("MenuMiCuenta") is not { } flyout)
        {
            return;
        }

        flyout.Items.Clear();
        flyout.Items.Add(CrearItem("Apariencia", MaterialIconKind.PaletteOutline, modelo.AbrirAparienciaCommand));
        flyout.Items.Add(new FAMenuFlyoutSeparator());
        flyout.Items.Add(CrearItem("Cerrar sesión", MaterialIconKind.Logout, modelo.CerrarSesionCommand));
    }

    private static void PoblarRamas(FAMenuFlyout flyout, string seccion, MainWindowViewModel modelo)
    {
        foreach (var acceso in modelo.ObtenerAccesosSeccion(seccion))
        {
            flyout.Items.Add(CrearRama(acceso, modelo));
        }
    }

    private static FAMenuFlyoutItemBase CrearRama(AccesoSeccion acceso, MainWindowViewModel modelo)
    {
        var icono = CrearFuenteIcono(acceso.Icono);
        var hijos = acceso.Pantalla is null ? modelo.ObtenerAccesosSeccion(acceso.Titulo) : [];
        if (hijos is [{ Pantalla: not null }] || hijos.Count == 0)
        {
            return CrearItem(
                acceso.Titulo,
                icono,
                acceso.Pantalla is null ? modelo.AbrirSeccionCommand : modelo.AbrirAccesoSeccionCommand,
                acceso.Pantalla is null ? acceso.Titulo : acceso);
        }

        var submenu = new FAMenuFlyoutSubItem
        {
            Text = acceso.Titulo,
            IconSource = icono,
        };
        submenu.Classes.Add(ClaseElementoMenu);
        AutomationProperties.SetName(submenu, acceso.Titulo);
        submenu.Items.Add(CrearItem($"Ver {acceso.Titulo}", icono, modelo.AbrirSeccionCommand, acceso.Titulo));
        submenu.Items.Add(new FAMenuFlyoutSeparator());

        var separadorSociosAgregado = false;
        foreach (var hijo in hijos)
        {
            if (string.Equals(acceso.Titulo, "Socios", StringComparison.Ordinal)
                && !separadorSociosAgregado
                && hijo.Pantalla is not PantallaSociosViewModel)
            {
                submenu.Items.Add(new FAMenuFlyoutSeparator());
                separadorSociosAgregado = true;
            }

            submenu.Items.Add(CrearRama(hijo, modelo));
        }

        return submenu;
    }

    private static FAMenuFlyoutItem CrearItem(
        string texto,
        MaterialIconKind icono,
        ICommand comando,
        object? parametro = null) =>
        CrearItem(texto, CrearFuenteIcono(icono), comando, parametro);

    private static FAMenuFlyoutItem CrearItem(
        string texto,
        FAPathIconSource icono,
        ICommand comando,
        object? parametro = null)
    {
        var item = new FAMenuFlyoutItem
        {
            Text = texto,
            IconSource = icono,
            Command = comando,
        };
        item.Classes.Add(ClaseElementoMenu);
        AutomationProperties.SetName(item, texto);
        if (parametro is not null)
        {
            item.CommandParameter = parametro;
        }

        return item;
    }

    private static FAPathIconSource CrearFuenteIcono(MaterialIconKind icono) =>
        new() { Data = ObtenerGeometriaMaterial(icono) };

    private static Geometry ObtenerGeometriaMaterial(MaterialIconKind icono) =>
        GeometriasMaterial.GetOrAdd(icono, static kind =>
            Geometry.Parse(MaterialIconDataProvider.GetData(kind)));
}
