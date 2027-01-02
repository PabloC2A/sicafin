using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de adopción documental de una resolución.</summary>
public sealed partial class PantallaAdoptarResolucion : UserControl
{
    private PantallaAdoptarResolucionViewModel? _modelo;

    public PantallaAdoptarResolucion() => InitializeComponent();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        DataContextChanged += CambiarContexto;
        Conectar();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        DataContextChanged -= CambiarContexto;
        Desconectar();
        base.OnDetachedFromVisualTree(e);
    }

    private void CambiarContexto(object? sender, EventArgs e) => Conectar();

    private void Conectar()
    {
        var modelo = DataContext as PantallaAdoptarResolucionViewModel;
        if (!ReferenceEquals(_modelo, modelo))
        {
            Desconectar();
            _modelo = modelo;
            _modelo?.ConectarSelector(SeleccionarActaAsync);
        }
    }

    private void Desconectar()
    {
        _modelo?.DesconectarSelector();
        _modelo = null;
    }

    private async Task SeleccionarActaAsync(Func<string, Stream, CancellationToken, Task> cargar, CancellationToken ct)
    {
        var proveedor = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (proveedor is not { CanOpen: true })
        {
            throw new NotSupportedException("El selector de archivos no está disponible.");
        }

        var archivos = await proveedor.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Seleccione el acta firmada", AllowMultiple = false });
        using var archivo = archivos.SingleOrDefault();
        if (archivo is null || ct.IsCancellationRequested)
        {
            return;
        }

        await using var contenido = await archivo.OpenReadAsync();
        await cargar(archivo.Name, contenido, ct);
    }
}
