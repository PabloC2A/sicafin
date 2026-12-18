using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Conecta el selector de actas únicamente mientras la vista está montada.</summary>
public sealed partial class PantallaTurnosCaja : UserControl
{
    private PantallaTurnosCajaViewModel? _modelo;
    private Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task>? _selector;
    private bool _adjunta;

    public PantallaTurnosCaja()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => ActualizarSelector();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _adjunta = true;
        ActualizarSelector();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _adjunta = false;
        ActualizarSelector();
        base.OnDetachedFromVisualTree(e);
    }

    private void ActualizarSelector()
    {
        var modelo = _adjunta ? DataContext as PantallaTurnosCajaViewModel : null;
        if (ReferenceEquals(_modelo, modelo))
        {
            return;
        }

        if (_modelo is not null && _selector is not null)
        {
            _modelo.DesconectarSelectorActa(_selector);
        }

        _modelo = modelo;
        _selector = null;
        if (modelo is not null)
        {
            _selector = SelectorArchivosAvalonia.CrearPara(this, "Seleccione el acta firmada del arqueo");
            modelo.ConectarSelectorActa(_selector);
        }
    }
}
