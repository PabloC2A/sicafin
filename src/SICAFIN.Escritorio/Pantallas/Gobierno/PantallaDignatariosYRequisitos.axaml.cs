using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de posesión, cese y verificación de requisitos de dignatarios.</summary>
public sealed partial class PantallaDignatariosYRequisitos : UserControl
{
    public PantallaDignatariosYRequisitos()
    {
        InitializeComponent();
        ConexionArchivos.Enlazar(this);
    }
}
