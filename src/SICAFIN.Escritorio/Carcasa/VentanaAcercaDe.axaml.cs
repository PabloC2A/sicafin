using Avalonia.Controls;
using Avalonia.Interactivity;

namespace SICAFIN.Escritorio;

/// <summary>Diálogo «Acerca de SICAFIN» con las licencias de terceros.</summary>
public sealed partial class VentanaAcercaDe : Window
{
    /// <summary>Crea el diálogo enlazado a los avisos incrustados.</summary>
    public VentanaAcercaDe()
    {
        InitializeComponent();
        DataContext = new VentanaAcercaDeViewModel();
    }

    /// <inheritdoc />
    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        AdaptadorPantallaVentana.AplicarADialogo(
            this,
            anchoDeseadoDip: 760,
            altoDeseadoDip: 600,
            anchoMinimoDeseadoDip: 480,
            altoMinimoDeseadoDip: 380);
    }

    private void Cerrar(object? sender, RoutedEventArgs e) => Close();
}
