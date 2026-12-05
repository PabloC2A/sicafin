using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de adopción documental de una resolución.</summary>
public sealed partial class PantallaAdoptarResolucion : UserControl
{
    public PantallaAdoptarResolucion()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is PantallaAdoptarResolucionViewModel modelo)
            {
                modelo.ConectarSelector(SeleccionarActaAsync);
            }
        };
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
