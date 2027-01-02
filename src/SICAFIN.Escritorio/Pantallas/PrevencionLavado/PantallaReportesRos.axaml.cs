using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

public sealed partial class PantallaReportesRos : UserControl
{
    private readonly ConexionArchivosPrevencion _archivos;

    public PantallaReportesRos()
    {
        _archivos = new(this);
        InitializeComponent();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        DataContextChanged += AlCambiarContexto;
        _archivos.Conectar();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        DataContextChanged -= AlCambiarContexto;
        (DataContext as PantallaReportesRosViewModel)?.AlDesmontarVista();
        _archivos.Desconectar();
        base.OnDetachedFromVisualTree(e);
    }

    private void AlCambiarContexto(object? sender, EventArgs e) => _archivos.Conectar();
}
