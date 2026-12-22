using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de baja de Socios.</summary>
public sealed partial class PantallaBajaSocio : UserControl
{
    private PantallaBajaSocioViewModel? _modelo;
    private Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task>? _selector;
    private bool _adjunta;

    public PantallaBajaSocio()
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
        var modelo = _adjunta ? DataContext as PantallaBajaSocioViewModel : null;
        if (ReferenceEquals(_modelo, modelo))
        {
            return;
        }

        if (_modelo is not null && _selector is not null)
        {
            _modelo.DesconectarSelector(_selector);
        }

        _modelo = modelo;
        _selector = null;
        if (modelo is not null)
        {
            var selector = SelectorArchivosAvalonia.CrearPara(this, "Seleccione el respaldo de baja del socio");
            _selector = selector;
            modelo.ConectarSelector(selector);
        }
    }
}
