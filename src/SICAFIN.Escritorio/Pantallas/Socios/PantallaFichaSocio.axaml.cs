using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de ficha de Socios.</summary>
public sealed partial class PantallaFichaSocio : UserControl
{
    public PantallaFichaSocio()
    {
        InitializeComponent();
    }

    private void AlElegirBaja(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not PantallaFichaSocioViewModel ficha)
        {
            return;
        }

        // El menú debe cerrarse antes de que la capa del drawer recuerde el foco.
        Dispatcher.UIThread.Post(() => _ = AbrirBajaAsync(ficha), DispatcherPriority.Background);
    }

    private async Task AbrirBajaAsync(PantallaFichaSocioViewModel ficha)
    {
        try
        {
            if (ReferenceEquals(DataContext, ficha) && IsEffectivelyVisible)
            {
                AccionesFicha.Focus();
                if (ficha.AbrirOperacionCommand.CanExecute("Baja"))
                {
                    await ficha.AbrirOperacionCommand.ExecuteAsync("Baja");
                }
            }
        }
        catch (Exception error) when (error is OperationCanceledException or ObjectDisposedException)
        {
            // El usuario cambió de contexto o cerró la sesión.
        }
        catch (Exception error)
        {
            Trace.TraceError("No se pudo abrir la baja del socio desde la ficha ({0}).", error.GetType().Name);
        }
    }
}
