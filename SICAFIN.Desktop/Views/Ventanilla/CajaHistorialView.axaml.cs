using Avalonia.Controls;
using Avalonia.Automation;
using SICAFIN.Application.Caja.Dtos;

namespace SICAFIN.Desktop.Views.Ventanilla;

public sealed partial class CajaHistorialView : UserControl
{
    public CajaHistorialView()
    {
        InitializeComponent();
    }

    private void NombrarTurno(object? sender, ContainerPreparedEventArgs e)
    {
        if (e.Container is ListBoxItem { Content: TurnoCajaDto turno } fila)
            AutomationProperties.SetName(fila, $"Turno del {turno.AperturaEn:dd/MM/yyyy HH:mm}, {turno.OperadorUsuario}, {turno.Estado}");
    }
}
