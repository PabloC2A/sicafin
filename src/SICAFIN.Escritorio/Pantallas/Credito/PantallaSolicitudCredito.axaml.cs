using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de presentación de solicitud, expediente documental y análisis 5C de crédito.</summary>
public sealed partial class PantallaSolicitudCredito : UserControl
{
    public PantallaSolicitudCredito()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is PantallaSolicitudCreditoViewModel modelo)
            {
                modelo.ConectarSelectorArchivo(
                    SelectorArchivosAvalonia.CrearPara(this, "Seleccione el documento habilitante del expediente"));
            }
        };
    }
}
