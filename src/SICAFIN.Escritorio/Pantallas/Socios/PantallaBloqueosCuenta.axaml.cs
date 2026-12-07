using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de consulta y gestión de órdenes judiciales y retenciones UAFE.</summary>
public sealed partial class PantallaBloqueosCuenta : UserControl
{
    public PantallaBloqueosCuenta()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is PantallaBloqueosCuentaViewModel modelo)
            {
                modelo.ConectarSelectorOficio(
                    SelectorArchivosAvalonia.CrearPara(this, "Seleccione el oficio judicial o UAFE digitalizado"));
            }
        };
    }
}
