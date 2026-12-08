using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de reportes ROS y registro manual de envío.</summary>
public sealed partial class PantallaReportesRos : UserControl
{
    public PantallaReportesRos()
    {
        InitializeComponent();
        ConexionArchivos.Enlazar(this);
    }
}
