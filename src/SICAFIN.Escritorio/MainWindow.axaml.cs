using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace SICAFIN.Escritorio;

/// <summary>Ventana principal de SICAFIN.</summary>
public sealed partial class MainWindow : Window
{
    /// <summary>Crea la ventana principal.</summary>
    public MainWindow() => InitializeComponent();

    // Manejador de evento: el async void es obligado; una falla al abrir el diálogo no debe
    // cerrar la aplicación, así que se registra y la ventana principal sigue abierta.
    private async void AbrirAcercaDe(object? sender, RoutedEventArgs e)
    {
        try
        {
            await new VentanaAcercaDe().ShowDialog(this).ConfigureAwait(true);
        }
        catch (InvalidOperationException error)
        {
            Trace.TraceError("No se pudo abrir «Acerca de SICAFIN»: {0}", error);
        }
    }
}
