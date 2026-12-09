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

    public static Func<string, byte[], CancellationToken, Task<bool>> CrearGuardadorPara(
        Visual origen,
        string titulo) =>
        async (nombreSugerido, datos, ct) =>
        {
            var proveedor = TopLevel.GetTopLevel(origen)?.StorageProvider;
            if (proveedor is not { CanSave: true })
            {
                throw new NotSupportedException("El selector de destino no está disponible.");
            }

            using var destino = await proveedor.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = titulo,
                SuggestedFileName = nombreSugerido,
                ShowOverwritePrompt = true,
            });
            if (destino is null || ct.IsCancellationRequested)
            {
                return false;
            }

            await using var flujo = await destino.OpenWriteAsync();
            ct.ThrowIfCancellationRequested();
            if (flujo.CanSeek)
            {
                flujo.SetLength(0);
            }

            await flujo.WriteAsync(datos, ct);
            return true;
        };

    public static Func<string, Task<string?>> CrearSelectorRutaPara(
        Visual origen,
        string titulo) =>
        async nombreSugerido =>
        {
            var proveedor = TopLevel.GetTopLevel(origen)?.StorageProvider;
            if (proveedor is not { CanSave: true })
            {
                throw new NotSupportedException("El selector de destino no está disponible.");
            }

            using var destino = await proveedor.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = titulo,
                SuggestedFileName = nombreSugerido,
                ShowOverwritePrompt = true,
            });
            return destino?.TryGetLocalPath();
        };
}

/// <summary>Enlaza el selector de archivos y el guardador de Avalonia con una pantalla operativa.</summary>
internal static class ConexionArchivos
{
    public static void Enlazar(UserControl vista) =>
        vista.DataContextChanged += (_, _) =>
        {
            if (vista.DataContext is PantallaOperativaViewModel modelo)
            {
                modelo.ConectarArchivos(
                    SelectorArchivosAvalonia.CrearPara(vista, "Seleccione el archivo"),
                    SelectorArchivosAvalonia.CrearGuardadorPara(vista, "Guardar archivo"));
            }
        };
}
