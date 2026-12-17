using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de baja de Socios.</summary>
public sealed partial class PantallaBajaSocio : UserControl
{
    public PantallaBajaSocio()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is PantallaBajaSocioViewModel modelo)
            {
                modelo.ConectarSelector(SelectorArchivosAvalonia.CrearPara(this, "Seleccione el respaldo de baja del socio"));
            }
        };
    }
}
