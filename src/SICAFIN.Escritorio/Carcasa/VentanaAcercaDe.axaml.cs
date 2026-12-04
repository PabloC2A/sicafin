using Avalonia.Controls;
using Avalonia.Interactivity;

namespace SICAFIN.Escritorio;

/// <summary>Diálogo «Acerca de SICAFIN» con las licencias de terceros (U-00 CA-10).</summary>
public sealed partial class VentanaAcercaDe : Window
{
    /// <summary>Crea el diálogo enlazado a los avisos incrustados.</summary>
    public VentanaAcercaDe()
    {
        InitializeComponent();
        DataContext = new VentanaAcercaDeViewModel();
    }

    private void Cerrar(object? sender, RoutedEventArgs e) => Close();
}
