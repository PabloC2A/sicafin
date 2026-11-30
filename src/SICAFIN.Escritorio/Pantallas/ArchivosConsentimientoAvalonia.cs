using Avalonia.Platform.Storage;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Adapta los selectores de archivos de Avalonia al flujo de consentimiento.</summary>
internal sealed class ArchivosConsentimientoAvalonia(Func<IStorageProvider> obtener)
{
    internal async Task SeleccionarAsync(Func<string, Stream, CancellationToken, Task> cargar, CancellationToken ct)
    {
        var proveedor = obtener();
        if (!proveedor.CanOpen)
        {
            throw new NotSupportedException("La plataforma no ofrece un selector de archivos.");
        }

        var archivos = await proveedor.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Seleccione el respaldo firmado",
            AllowMultiple = false,
        });

        using var archivo = archivos.SingleOrDefault();
        if (archivo is null || ct.IsCancellationRequested)
        {
            return;
        }

        await using var contenido = await archivo.OpenReadAsync();
        await cargar(archivo.Name, contenido, ct);
    }

    internal async Task<bool> GuardarAsync(ArchivoConsentimiento respaldo, CancellationToken ct)
    {
        var proveedor = obtener();
        if (!proveedor.CanSave)
        {
            throw new NotSupportedException("La plataforma no ofrece un selector de destino.");
        }

        using var destino = await proveedor.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Guardar respaldo del consentimiento",
            SuggestedFileName = respaldo.Nombre,
            ShowOverwritePrompt = true,
        });

        if (destino is null || ct.IsCancellationRequested)
        {
            return false;
        }

        await using var contenido = await destino.OpenWriteAsync();
        ct.ThrowIfCancellationRequested();
        if (contenido.CanSeek)
        {
            contenido.SetLength(0);
        }

        await contenido.WriteAsync(respaldo.Contenido, ct);
        return true;
    }
}
