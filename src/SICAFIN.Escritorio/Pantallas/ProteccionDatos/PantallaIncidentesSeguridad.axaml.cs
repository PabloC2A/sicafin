using Avalonia.Controls;
using Avalonia.Interactivity;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de gestión de incidentes de seguridad LOPDP.</summary>
public sealed partial class PantallaIncidentesSeguridad : UserControl
{
    public PantallaIncidentesSeguridad() => InitializeComponent();

    private void AlSeleccionarFilaAccion(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: FilaTexto fila }
            && DataContext is PantallaIncidentesSeguridadViewModel modelo
            && !ReferenceEquals(modelo.TablaIncidentes.Seleccionada, fila))
        {
            modelo.TablaIncidentes.Seleccionada = fila;
        }
    }
}
