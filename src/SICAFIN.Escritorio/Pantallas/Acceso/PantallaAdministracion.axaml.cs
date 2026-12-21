using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Controles.Dialogos;
using SICAFIN.Escritorio.Controles.Formularios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de inicio de sesión Seguridad y administración.</summary>
public sealed partial class PantallaAdministracion : UserControl
{
    private const double UmbralCompacto = 900;

    /// <summary>Inicializa los componentes visuales declarados en XAML.</summary>
    public PantallaAdministracion()
    {
        InitializeComponent();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Loaded += AlCargar;
        AddHandler(KeyDownEvent, AlPresionarTecla, RoutingStrategies.Tunnel);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Loaded -= AlCargar;
        RemoveHandler(KeyDownEvent, AlPresionarTecla);
        base.OnDetachedFromVisualTree(e);
    }

    private void AlCargar(object? sender, RoutedEventArgs e)
    {
        if (Bounds.Width >= UmbralCompacto)
        {
            UsuarioAcceso.Focus();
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

        await PresentadorAcercaDe.MostrarAsync(propietario).ConfigureAwait(true);
    }
}
