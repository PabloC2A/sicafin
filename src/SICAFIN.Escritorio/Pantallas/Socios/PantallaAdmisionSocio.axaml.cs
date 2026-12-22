using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de admisión de Socios.</summary>
public sealed partial class PantallaAdmisionSocio : UserControl
{
    private PantallaAdmisionSocioViewModel? _modelo;
    private Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task>? _selector;
    private bool _adjunta;

    public PantallaAdmisionSocio()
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
        var modelo = _adjunta ? DataContext as PantallaAdmisionSocioViewModel : null;
        if (ReferenceEquals(_modelo, modelo))
        {
            return;
        }

        if (_modelo is not null && _selector is not null)
        {
            _modelo.DesconectarSelectores(_selector);
        }

        _modelo = modelo;
        _selector = null;
        if (modelo is not null)
        {
            var selector = SelectorArchivosAvalonia.CrearPara(this, "Seleccione la solicitud firmada de admisión");
            _selector = selector;
            modelo.ConectarSelectores(selector, SelectorArchivosAvalonia.CrearPara(this, "Seleccione la evidencia de vínculo común"));
        }
    }
}
