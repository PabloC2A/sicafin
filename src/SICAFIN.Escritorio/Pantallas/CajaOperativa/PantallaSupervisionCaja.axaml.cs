using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Conecta el selector de actas únicamente mientras la vista está montada.</summary>
public sealed partial class PantallaSupervisionCaja : UserControl
{
    private PantallaSupervisionCajaViewModel? _modelo;
    private Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task>? _selector;
    private bool _adjunta;

    public PantallaSupervisionCaja()
    {
        InitializeComponent();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _adjunta = true;
        DataContextChanged += AlCambiarModelo;
        ActualizarSelector();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _adjunta = false;
        DataContextChanged -= AlCambiarModelo;
        ActualizarSelector();
        base.OnDetachedFromVisualTree(e);
    }

    private void AlCambiarModelo(object? sender, EventArgs e) => ActualizarSelector();

    private void ActualizarSelector()
    {
        var modelo = _adjunta ? DataContext as PantallaSupervisionCajaViewModel : null;
        if (ReferenceEquals(_modelo, modelo))
        {
            return;
        }

        if (_modelo is not null && _selector is not null)
        {
            _modelo.DesconectarSelectorActa(_selector);
            _modelo.AlDesmontarVista();
        }

        _modelo = modelo;
        _selector = null;
        if (modelo is not null)
        {
            _selector = SelectorArchivosAvalonia.CrearPara(this, "Seleccione el acta firmada del arqueo sorpresivo");
            modelo.ConectarSelectorActa(_selector);
        }
    }
}
