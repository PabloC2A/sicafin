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
        Dispatcher.UIThread.Post(async () =>
        {
            if (ReferenceEquals(DataContext, ficha) && IsEffectivelyVisible)
            {
                AccionesFicha.Focus();
                if (ficha.AbrirOperacionCommand.CanExecute("Baja"))
                {
                    await ficha.AbrirOperacionCommand.ExecuteAsync("Baja");
                }
            }
        }, DispatcherPriority.Background);
    }
}
