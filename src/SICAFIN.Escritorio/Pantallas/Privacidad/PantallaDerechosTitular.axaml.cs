using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista para atender derechos del titular y portabilidad LOPDP.</summary>
public sealed partial class PantallaDerechosTitular : UserControl
{
    public PantallaDerechosTitular()
    {
        InitializeComponent();
        ConexionArchivos.Enlazar(this);
    }
}
