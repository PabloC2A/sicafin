using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista para atender derechos del titular y portabilidad LOPDP.</summary>
public sealed partial class PantallaDerechosTitular : UserControl
{
    private PantallaDerechosTitularViewModel? _conectada;
    private bool _adjunta;

    public PantallaDerechosTitular()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => ActualizarSelector();
    }

    protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _adjunta = true;
        ActualizarSelector();
    }

    protected override void OnDetachedFromVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        _adjunta = false;
        ActualizarSelector();
        base.OnDetachedFromVisualTree(e);
    }

    private void ActualizarSelector()
    {
        var actual = _adjunta ? DataContext as PantallaDerechosTitularViewModel : null;
        if (ReferenceEquals(actual, _conectada))
        {
            return;
        }

        _conectada?.ConectarArchivos(null!, null!);
        _conectada = actual;
        _conectada?.ConectarArchivos(
            SelectorArchivosAvalonia.CrearPara(this, "Seleccione el archivo"),
            SelectorArchivosAvalonia.CrearGuardadorPara(this, "Guardar archivo"));
    }
}
