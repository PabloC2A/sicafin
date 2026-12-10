using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de supervisión de caja, doble firma, arqueos sorpresivos y reversos.</summary>
public sealed partial class PantallaSupervisionCaja : UserControl
{
    public PantallaSupervisionCaja()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is PantallaSupervisionCajaViewModel modelo)
            {
                modelo.ConectarSelectorActa(
                    SelectorArchivosAvalonia.CrearPara(this, "Seleccione el acta firmada del arqueo sorpresivo"));
            }
        };
    }
}
