using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de consulta y versionamiento del manual de crédito.</summary>
public sealed partial class PantallaManualCredito : UserControl
{
    public PantallaManualCredito()
    {
        InitializeComponent();
        ConexionArchivos.Enlazar(this);
    }
}
