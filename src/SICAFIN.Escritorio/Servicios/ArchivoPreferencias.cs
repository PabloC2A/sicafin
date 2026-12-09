using System.Text.Json;

namespace SICAFIN.Escritorio.Servicios;

/// <summary>Reemplazo atómico de preferencias locales, con archivo temporal único por escritura.</summary>
internal static class ArchivoPreferencias
{
    public static void Guardar<T>(string ruta, T preferencia)
    {
        var destino = Path.GetFullPath(ruta);
        var temporal = destino + "." + Guid.CreateVersion7().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
            File.WriteAllText(temporal, JsonSerializer.Serialize(preferencia));
            File.Move(temporal, destino, overwrite: true);
        }
        finally
        {
            // La limpieza no debe ocultar el fallo que impidió guardar la preferencia.
            try
            {
                File.Delete(temporal);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Ignorado intencionalmente para preservar la excepción original.
            }
        }
    }
}
