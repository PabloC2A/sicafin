using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Selector reutilizable de archivos digitales sobre Avalonia StorageProvider.</summary>
internal static class SelectorArchivosAvalonia
{
    public static Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task> CrearPara(
        Visual origen,
        string titulo) =>
        async (cargar, ct) =>
        {
            var proveedor = TopLevel.GetTopLevel(origen)?.StorageProvider;
            if (proveedor is not { CanOpen: true })
            {
                throw new NotSupportedException("El selector de archivos no está disponible.");
            }

            var archivos = await proveedor.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = titulo,
                AllowMultiple = false,
            });
            using var archivo = archivos.SingleOrDefault();
            if (archivo is null || ct.IsCancellationRequested)
            {
                return;
            }

            await using var contenido = await archivo.OpenReadAsync();
            await cargar(archivo.Name, contenido, ct);
        };
}
