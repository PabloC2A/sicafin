using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de inicio de sesión para D13 Seguridad y administración (SCRUM-31).</summary>
public sealed partial class PantallaAdministracion : UserControl
{
    /// <summary>Inicializa los componentes visuales declarados en XAML.</summary>
    public PantallaAdministracion()
    {
        InitializeComponent();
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
