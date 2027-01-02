using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de consulta y gestión de órdenes judiciales y retenciones UAFE.</summary>
public sealed partial class PantallaBloqueosCuenta : UserControl
{
    private PantallaBloqueosCuentaViewModel? _modelo;

    public PantallaBloqueosCuenta()
    {
        InitializeComponent();
        DataContextChanged += AlCambiarContexto;
    }

    private void AlCambiarContexto(object? sender, EventArgs e)
    {
        _modelo?.DesconectarVista();
        _modelo = DataContext as PantallaBloqueosCuentaViewModel;
        _modelo?.ConectarSelectorOficio(
            SelectorArchivosAvalonia.CrearPara(this, "Seleccione el oficio judicial o UAFE digitalizado"));
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _modelo?.DesconectarVista();
        _modelo = null;
        DataContextChanged -= AlCambiarContexto;
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        DataContextChanged -= AlCambiarContexto;
        DataContextChanged += AlCambiarContexto;
        AlCambiarContexto(this, EventArgs.Empty);
    }
}
