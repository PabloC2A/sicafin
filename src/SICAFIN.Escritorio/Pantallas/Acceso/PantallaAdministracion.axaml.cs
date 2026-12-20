using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Controles.Formularios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de inicio de sesión Seguridad y administración.</summary>
public sealed partial class PantallaAdministracion : UserControl
{
    private const double UmbralCompacto = 900;
    private const double UmbralPaddingReducido = 480;
    private double _ultimoAncho = double.NaN;

    /// <summary>Inicializa los componentes visuales declarados en XAML.</summary>
    public PantallaAdministracion()
    {
        InitializeComponent();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Loaded += AlCargar;
        SizeChanged += AlCambiarTamano;
        AddHandler(KeyDownEvent, AlPresionarTecla, RoutingStrategies.Tunnel);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Loaded -= AlCargar;
        SizeChanged -= AlCambiarTamano;
        RemoveHandler(KeyDownEvent, AlPresionarTecla);
        base.OnDetachedFromVisualTree(e);
    }

    private void AlCambiarTamano(object? sender, SizeChangedEventArgs e) => AdaptarAncho();

    private void AlCargar(object? sender, RoutedEventArgs e)
    {
        AdaptarAncho();
        if (Bounds.Width >= UmbralCompacto)
        {
            UsuarioAcceso.Focus();
        }
    }

    private void AdaptarAncho()
    {
        var ancho = Bounds.Width;
        var anterior = _ultimoAncho;
        if (!double.IsFinite(ancho) || ancho <= 0 || ancho == anterior)
        {
            return;
        }

        _ultimoAncho = ancho;
        var compacto = ancho < UmbralCompacto;
        if (double.IsNaN(anterior) || compacto != (anterior < UmbralCompacto))
        {
            AdaptarDistribucion(compacto);
        }

        if (compacto)
        {
            PresentacionMarca.Width = Math.Clamp(ancho - 48, 200, 420);
            PresentacionMarca.Height = Math.Clamp(ancho * 0.76, 210, 380);
        }

        var paddingReducido = ancho < UmbralPaddingReducido;
        if (double.IsNaN(anterior) || paddingReducido != (anterior < UmbralPaddingReducido))
        {
            FormularioAcceso.Padding = new Thickness(paddingReducido ? 22 : 32);
        }
    }

    private void AdaptarDistribucion(bool compacto)
    {
        DisposicionAcceso.ColumnDefinitions = new ColumnDefinitions(compacto ? "*" : "1.15*,1*");
        DisposicionAcceso.RowDefinitions = new RowDefinitions(compacto ? "Auto,Auto" : "*");

        Grid.SetColumn(PanelFormulario, compacto ? 0 : 1);
        Grid.SetRow(PanelFormulario, compacto ? 1 : 0);
        PanelFormulario.Margin = new Thickness(0, 0, compacto ? 0 : 16, 0);
        PanelFormulario.VerticalScrollBarVisibility = compacto
            ? ScrollBarVisibility.Disabled
            : ScrollBarVisibility.Auto;
        DesplazamientoAcceso.VerticalScrollBarVisibility = compacto
            ? ScrollBarVisibility.Auto
            : ScrollBarVisibility.Disabled;

        PresentacionMarca.Margin = compacto ? default : new Thickness(0, 0, 40, 0);
        if (!compacto)
        {
            PresentacionMarca.Width = double.NaN;
            PresentacionMarca.Height = double.NaN;
        }
    }

    private void AlPresionarTecla(object? sender, KeyEventArgs e)
    {
        if (e.Handled || e.Key != Key.Enter || DataContext is not PantallaAdministracionViewModel modelo)
        {
            return;
        }

        var enfocado = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
        if (ReferenceEquals(enfocado, UsuarioAcceso))
        {
            CampoClaveAcceso.EnfocarEntrada();
            e.Handled = true;
            return;
        }

        if (enfocado is not TextBox campo
            || campo.FindAncestorOfType<CampoContrasenia>() is null)
        {
            return;
        }

        if (modelo.IniciarSesionCommand.CanExecute(null))
        {
            modelo.IniciarSesionCommand.Execute(null);
        }

        e.Handled = true;
    }

    // Manejador de evento: el async void es obligado; una falla al abrir el diálogo no debe
    // cerrar la aplicación, así que se registra y la ventana de acceso sigue abierta.
    private async void AbrirAcercaDe(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is not Window propietario)
        {
            return;
        }

        try
        {
            await new VentanaAcercaDe().ShowDialog(propietario).ConfigureAwait(true);
        }
        catch (InvalidOperationException error)
        {
            Trace.TraceError("No se pudo abrir «Acerca de SICAFIN»: {0}", error.GetType().Name);
        }
    }
}
