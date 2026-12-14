using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;

namespace SICAFIN.Escritorio;

/// <summary>Ventana principal de SICAFIN.</summary>
public sealed partial class MainWindow : Window
{
    private PixelRect? _ultimaPantalla;

    /// <summary>Crea la ventana principal.</summary>
    public MainWindow()
    {
        InitializeComponent();
        PositionChanged += AlCambiarPosicion;
    }

    /// <inheritdoc />
    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        var geometria = AdaptadorPantallaVentana.AplicarAVentanaPrincipal(this);
        _ultimaPantalla = Screens?.ScreenFromWindow(this)?.WorkingArea;

        if (DataContext is MainWindowViewModel vm)
        {
            var anchoReferencia = geometria is not null
                ? (geometria.EstadoInicial == WindowState.Maximized
                    ? (_ultimaPantalla?.Width ?? 0) / Math.Max(0.25, Screens?.ScreenFromWindow(this)?.Scaling ?? 1.0)
                    : geometria.AnchoDip)
                : ClientSize.Width;

            if (anchoReferencia > 0)
            {
                vm.AjustarBarraLateralPorAncho(anchoReferencia);
            }
        }
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ClientSizeProperty
            && DataContext is MainWindowViewModel vm
            && ClientSize.Width > 0)
        {
            vm.AjustarBarraLateralPorAncho(ClientSize.Width);
        }
    }

    /// <inheritdoc />
    protected override void OnClosed(EventArgs e)
    {
        PositionChanged -= AlCambiarPosicion;
        base.OnClosed(e);
    }

    private void AlCambiarPosicion(object? sender, PixelPointEventArgs e)
    {
        var pantallaActual = Screens?.ScreenFromWindow(this);
        if (pantallaActual is null || pantallaActual.WorkingArea == _ultimaPantalla)
        {
            return;
        }

        _ultimaPantalla = pantallaActual.WorkingArea;
        AdaptadorPantallaVentana.ReajustarLimitesParaPantallaActual(this);
    }

    // Manejador de evento: el async void es obligado; una falla al abrir el diálogo no debe
    // cerrar la aplicación, así que se registra y la ventana principal sigue abierta.
    private async void AbrirAcercaDe(object? sender, EventArgs e)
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
