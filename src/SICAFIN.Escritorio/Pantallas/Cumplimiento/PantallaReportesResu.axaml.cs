using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de reportes RESU y registro manual de envío.</summary>
public sealed partial class PantallaReportesResu : UserControl
{
    public PantallaReportesResu()
    {
        InitializeComponent();
        ConexionArchivos.Enlazar(this);
    }
}
