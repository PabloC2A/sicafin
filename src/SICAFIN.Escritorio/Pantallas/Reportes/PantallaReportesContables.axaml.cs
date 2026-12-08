using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de consulta y exportación PDF/Excel de reportes contables (D10 y Comun).</summary>
public sealed partial class PantallaReportesContables : UserControl
{
    public PantallaReportesContables()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is PantallaReportesContablesViewModel modelo)
            {
                modelo.ConectarGuardador(SelectorArchivosAvalonia.CrearGuardadorPara(this, "Guardar reporte contable"));
                modelo.ConectarSelectorRuta(SelectorArchivosAvalonia.CrearSelectorRutaPara(this, "Exportar reporte contable"));
            }
        };
    }
}
