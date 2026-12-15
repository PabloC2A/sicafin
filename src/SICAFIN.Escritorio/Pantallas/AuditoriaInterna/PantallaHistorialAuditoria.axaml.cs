using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista del historial funcional de auditoría (Audit Trail).</summary>
public sealed partial class PantallaHistorialAuditoria : UserControl
{
    public PantallaHistorialAuditoria()
    {
        InitializeComponent();
        ConexionArchivos.Enlazar(this);
    }
}
