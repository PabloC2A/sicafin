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
    /// <summary>Inicializa los componentes visuales declarados en XAML.</summary>
    public PantallaAdministracion()
    {
        InitializeComponent();
        Loaded += AlCargar;
        SizeChanged += (_, _) => AdaptarAncho();
        AddHandler(KeyDownEvent, AlPresionarTecla, RoutingStrategies.Tunnel);
    }

    private void AlCargar(object? sender, RoutedEventArgs e)
    {
        AdaptarAncho();
        if (Bounds.Width >= 900)
        {
            this.FindControl<TextBox>("UsuarioAcceso")?.Focus();
        }
    }

    private void AdaptarAncho()
    {
        if (this.FindControl<Grid>("DisposicionAcceso") is not { } disposicion
            || this.FindControl<Viewbox>("PresentacionMarca") is not { } marca
            || this.FindControl<ScrollViewer>("PanelFormulario") is not { } panelFormulario
            || this.FindControl<ScrollViewer>("DesplazamientoAcceso") is not { } desplazamiento
            || this.FindControl<Border>("FormularioAcceso") is not { } formulario)
        {
            return;
        }

        var compacto = Bounds.Width < 900;
        disposicion.ColumnDefinitions = new ColumnDefinitions(compacto ? "*" : "1.15*,1*");
        disposicion.RowDefinitions = new RowDefinitions(compacto ? "Auto,Auto" : "*");

        Grid.SetColumn(panelFormulario, compacto ? 0 : 1);
        Grid.SetRow(panelFormulario, compacto ? 1 : 0);
        panelFormulario.Margin = new Thickness(0, 0, compacto ? 0 : 16, 0);
        panelFormulario.VerticalScrollBarVisibility = compacto
            ? ScrollBarVisibility.Disabled
            : ScrollBarVisibility.Auto;
        desplazamiento.VerticalScrollBarVisibility = compacto
            ? ScrollBarVisibility.Auto
            : ScrollBarVisibility.Disabled;

        if (compacto)
        {
            marca.Margin = default;
            marca.Width = Math.Clamp(Bounds.Width - 48, 200, 440);
            marca.Height = Math.Clamp(Bounds.Width * 0.76, 210, 380);
        }
        else
        {
            marca.Margin = new Thickness(0, 0, 40, 0);
            marca.Width = double.NaN;
            marca.Height = double.NaN;
        }

        formulario.Padding = new Thickness(Bounds.Width < 480 ? 22 : 32);
    }

    private void AlPresionarTecla(object? sender, KeyEventArgs e)
    {
        if (e.Handled || e.Key != Key.Enter || DataContext is not PantallaAdministracionViewModel modelo)
        {
            return;
        }

        var enfocado = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
        var usuario = this.FindControl<TextBox>("UsuarioAcceso");
        if (ReferenceEquals(enfocado, usuario))
        {
            this.FindControl<CampoContrasenia>("CampoClaveAcceso")?.EnfocarEntrada();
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
            Trace.TraceError("No se pudo abrir «Acerca de SICAFIN»: {0}", error);
        }
    }
}
