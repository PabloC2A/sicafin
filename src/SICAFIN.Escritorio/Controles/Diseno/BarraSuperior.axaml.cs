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

    /// <summary>Evento emitido cuando el usuario abre el diálogo «Acerca de SICAFIN».</summary>
    public event EventHandler? AcercaDeSolicitado;

    /// <summary>Inicializa la barra superior.</summary>
    public BarraSuperior() => InitializeComponent();

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        VincularModelo();
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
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
        if (change.Property == DataContextProperty)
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
            LimpiarMenu("MenuAdministracion");
            return;
        }

        PoblarMenuInstitucion(_modelo);
        PoblarMenuContabilidad(_modelo);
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
        if (modelo.PantallasMenuInstitucion.Count == 0)
        {
            return;
        }

        var socios = new MenuItem { Header = "Socios" };
        foreach (var pantalla in modelo.PantallasMenuInstitucion)
        {
            socios.Items.Add(CrearElementoPantalla(pantalla, modelo));
        }

        flyout.Items.Add(socios);
    }

    private void PoblarMenuContabilidad(MainWindowViewModel modelo)
    {
        if (this.FindControl<Button>("MenuContabilidad")?.Flyout is not MenuFlyout flyout)
        {
            return;
        }

        flyout.Items.Clear();
        if (modelo.PantallasMenuContabilidad is [var pantalla])
        {
            flyout.Items.Add(CrearElementoPantalla(pantalla, modelo));
        }
    }

    private void PoblarMenuAdministracion(MainWindowViewModel modelo)
    {
        if (this.FindControl<Button>("MenuAdministracion")?.Flyout is not MenuFlyout flyout)
        {
            return;
        }

        flyout.Items.Clear();
        AgregarAccesoArea(flyout, "Usuarios", MaterialIconKind.AccountGroupOutline, modelo.PantallasAdminSeguridad, modelo);
        AgregarAccesoArea(flyout, "Organización", MaterialIconKind.OfficeBuildingOutline, modelo.PantallasAdminOrganizacion, modelo);
        AgregarAccesoArea(flyout, "Sistema", MaterialIconKind.CogOutline, modelo.PantallasAdminSistema, modelo);
        AgregarAccesoArea(flyout, "Productos", MaterialIconKind.PiggyBankOutline, modelo.PantallasAdminProductos, modelo);
    }

    private static void AgregarAccesoArea(
        MenuFlyout flyout,
        string titulo,
        MaterialIconKind icono,
        IReadOnlyList<IPantalla> pantallas,
        MainWindowViewModel modelo)
    {
        if (pantallas.Count > 0)
        {
            flyout.Items.Add(CrearElementoPantalla(pantallas[0], modelo, titulo, icono));
        }
    }

    private static MenuItem CrearElementoPantalla(
        IPantalla pantalla, MainWindowViewModel modelo, string? titulo = null, MaterialIconKind? icono = null) =>
        new()
        {
            Header = new EtiquetaIcono
            {
                Icono = icono ?? ObtenerIcono(pantalla),
                Texto = titulo ?? pantalla.Titulo,
                TamanoIcono = 18,
                Separacion = 10,
                Negrita = false,
            },
            Command = modelo.AbrirPantallaCommand,
            CommandParameter = pantalla,
        };

    private static MaterialIconKind ObtenerIcono(IPantalla pantalla) => pantalla switch
    {
        PantallaSociosViewModel => MaterialIconKind.AccountMultipleOutline,
        PantallaConsentimientoViewModel => MaterialIconKind.ShieldCheckOutline,
        PantallaAdoptarResolucionViewModel => MaterialIconKind.FileDocumentOutline,
        PantallaContabilidadViewModel => MaterialIconKind.BookSearchOutline,
        PantallaUsuariosViewModel => MaterialIconKind.AccountGroupOutline,
        PantallaCrearRolViewModel => MaterialIconKind.ShieldAccountOutline,
        PantallaSuplenciaViewModel => MaterialIconKind.CalendarCheckOutline,
        PantallaInstitucionViewModel => MaterialIconKind.OfficeBuildingOutline,
        PantallaCajasViewModel => MaterialIconKind.CashRegister,
        PantallaTiposTransaccionViewModel => MaterialIconKind.SwapHorizontal,
        PantallaCatalogosExternosViewModel => MaterialIconKind.CogOutline,
        PantallaCargarCatalogoViewModel => MaterialIconKind.UploadOutline,
        PantallaConsultarTraduccionViewModel => MaterialIconKind.Magnify,
        PantallaNormativaViewModel => MaterialIconKind.PiggyBankOutline,
        _ => MaterialIconKind.FileDocumentOutline,
    };
}
