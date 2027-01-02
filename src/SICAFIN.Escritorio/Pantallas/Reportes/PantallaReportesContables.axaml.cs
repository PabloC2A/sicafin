using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de consulta y exportación PDF/Excel de reportes contables.</summary>
public sealed partial class PantallaReportesContables : UserControl
{
    public PantallaReportesContables()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => ConectarActual();
        AttachedToVisualTree += (_, _) => ConectarActual();
        DetachedFromVisualTree += (_, _) =>
        {
            _modelo?.DesconectarArchivos();
            _modelo = null;
        };
    }

    private PantallaReportesContablesViewModel? _modelo;

    private void ConectarActual()
    {
        _modelo?.DesconectarArchivos();
        _modelo = null;
        if (DataContext is not PantallaReportesContablesViewModel modelo)
        {
            return;
        }

        _modelo = modelo;
        modelo.ConectarGuardador(SelectorArchivosAvalonia.CrearGuardadorPara(this, "Guardar reporte contable"));
        modelo.ConectarSelectorRuta(SelectorArchivosAvalonia.CrearSelectorRutaPara(this, "Exportar reporte contable"));
    }
}
