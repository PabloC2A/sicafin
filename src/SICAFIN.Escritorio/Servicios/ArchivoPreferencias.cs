using System.Text.Json;

namespace SICAFIN.Escritorio.Servicios;

/// <summary>Lectura acotada y reemplazo atómico de preferencias locales del equipo.</summary>
internal static class ArchivoPreferencias
{
    internal const int TamanoMaximoBytes = 4096;

    private static readonly JsonSerializerOptions OpcionesJson = new()
    {
        MaxDepth = 4,
    };

    public static T? Leer<T>(string ruta, int tamanoMaximoBytes = TamanoMaximoBytes, JsonSerializerOptions? opcionesJson = null)
    {
        var origen = Path.GetFullPath(ruta);
        ValidarSinVinculoSimbolico(origen);
        var info = new FileInfo(origen);
        if (!info.Exists)
        {
            return default;
        }

        if (info.Length > tamanoMaximoBytes)
        {
            throw new InvalidDataException($"El archivo de preferencias excede el tamaño máximo permitido ({tamanoMaximoBytes} bytes).");
        }

        using var flujo = new FileStream(origen, FileMode.Open, FileAccess.Read, FileShare.Read);
        return JsonSerializer.Deserialize<T>(flujo, opcionesJson ?? OpcionesJson);
    }

    public static void Guardar<T>(string ruta, T preferencia, JsonSerializerOptions? opcionesJson = null)
    {
        var destino = Path.GetFullPath(ruta);
        var directorio = Path.GetDirectoryName(destino);
        if (string.IsNullOrWhiteSpace(directorio))
        {
            throw new InvalidOperationException("La ruta de preferencias debe incluir un directorio contenedor válido.");
        }

        ValidarSinVinculoSimbolico(directorio);
        ValidarSinVinculoSimbolico(destino);

        var temporal = destino + "." + Guid.CreateVersion7().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(directorio);
            ValidarSinVinculoSimbolico(directorio);
            File.WriteAllText(temporal, JsonSerializer.Serialize(preferencia, opcionesJson ?? OpcionesJson));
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

    private static void ValidarSinVinculoSimbolico(string ruta)
    {
        if (!File.Exists(ruta) && !Directory.Exists(ruta))
        {
            return;
        }

        var atributos = File.GetAttributes(ruta);
        if ((atributos & FileAttributes.ReparsePoint) != 0)
        {
            throw new UnauthorizedAccessException("No se permiten enlaces simbólicos en la ruta de preferencias locales.");
        }
    }
}
