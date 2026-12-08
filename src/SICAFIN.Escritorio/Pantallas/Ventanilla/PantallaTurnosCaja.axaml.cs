using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de apertura, arqueo y cierre de turnos de caja en ventanilla.</summary>
public sealed partial class PantallaTurnosCaja : UserControl
{
    public PantallaTurnosCaja()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is PantallaTurnosCajaViewModel modelo)
            {
                modelo.ConectarSelectorActa(
                    SelectorArchivosAvalonia.CrearPara(this, "Seleccione el acta firmada del arqueo"));
            }
        };
    }
}
