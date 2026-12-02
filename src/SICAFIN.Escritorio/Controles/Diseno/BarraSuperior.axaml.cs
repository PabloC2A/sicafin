using Avalonia.Controls;
using Avalonia.Interactivity;

namespace SICAFIN.Escritorio.Controles.Diseno;

/// <summary>Barra superior institucional de la ventana principal.</summary>
public sealed partial class BarraSuperior : UserControl
{
    /// <summary>Evento emitido cuando el usuario abre el diálogo «Acerca de SICAFIN».</summary>
    public event EventHandler? AcercaDeSolicitado;

    /// <summary>Inicializa la barra superior.</summary>
    public BarraSuperior() => InitializeComponent();

    private void AlSolicitarAcercaDe(object? sender, RoutedEventArgs e) =>
        AcercaDeSolicitado?.Invoke(this, EventArgs.Empty);
}
