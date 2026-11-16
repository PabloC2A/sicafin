using Avalonia.Platform.Storage;

namespace SICAFIN.Desktop.Services;

/// <summary>El selector pertenece a la ventana; la recuperación requiere una ruta local.</summary>
internal static class SelectorRespaldo
{
    public static async Task<string?> SeleccionarAsync(IStorageProvider storage)
    {
        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Seleccionar respaldo de SICAFIN",
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType("Base de SICAFIN") { Patterns = ["*.db"] }]
        });
        try
        {
            if (files.Count == 0) return null;
            return files[0].TryGetLocalPath()
                ?? throw new NotSupportedException("El respaldo debe ser un archivo local.");
        }
        finally
        {
            foreach (var file in files) file.Dispose();
        }
    }
}
