using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de configuración, generación y registro de envío manual de estructuras reglamentarias (D10).</summary>
public sealed partial class PantallaEstructurasReporte : UserControl
{
    public PantallaEstructurasReporte()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is PantallaEstructurasReporteViewModel modelo)
            {
                modelo.ConectarGuardador(SelectorArchivosAvalonia.CrearGuardadorPara(this, "Guardar archivo de estructura"));
            }
        };
    }
}
