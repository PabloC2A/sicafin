using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de presentación de solicitud, expediente documental y análisis 5C de crédito.</summary>
public sealed partial class PantallaSolicitudCredito : UserControl
{
    private PantallaSolicitudCreditoViewModel? _modelo;

    public PantallaSolicitudCredito()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            _modelo?.DesconectarSelectorArchivo();
            _modelo = DataContext as PantallaSolicitudCreditoViewModel;
            if (_modelo is { } modelo)
            {
                modelo.ConectarSelectorArchivo(
                    SelectorArchivosAvalonia.CrearPara(this, "Seleccione el documento habilitante del expediente"));
            }
        };
        DetachedFromVisualTree += (_, _) => _modelo?.DesconectarSelectorArchivo();
        AttachedToVisualTree += (_, _) => _modelo?.ConectarSelectorArchivo(
            SelectorArchivosAvalonia.CrearPara(this, "Seleccione el documento habilitante del expediente"));
    }
}
