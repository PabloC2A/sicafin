using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de admisión de Socios.</summary>
public sealed partial class PantallaAdmisionSocio : UserControl
{
    public PantallaAdmisionSocio()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is PantallaAdmisionSocioViewModel modelo)
            {
                modelo.ConectarSelectores(
                    SelectorArchivosAvalonia.CrearPara(this, "Seleccione la solicitud firmada de admisión"),
                    SelectorArchivosAvalonia.CrearPara(this, "Seleccione la evidencia de vínculo común"));
            }
        };
    }
}
