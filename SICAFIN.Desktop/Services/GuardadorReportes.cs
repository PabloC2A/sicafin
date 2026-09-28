using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace SICAFIN.Desktop.Services;

/// <summary>
/// Guarda reportes generados (PDF/Excel) en Descargas y los abre con la
/// aplicación predeterminada. Centraliza lo que cada pantalla hacía a mano
/// en AppData (carpeta oculta donde el usuario no los encontraba).
/// </summary>
public static class GuardadorReportes
{
    /// <summary>
    /// Nombre de archivo con marca de hora local para no sobrescribir exportaciones
    /// previas. Es hora de reloj del equipo (no fecha operativa): solo distingue archivos.
    /// </summary>
    public static string NombreUnico(string prefijo, string extension)
        => $"{prefijo}-{DateTime.Now:yyyyMMdd-HHmmss}.{extension}";

    public static async Task<string> GuardarYAbrirAsync(byte[] contenido, string nombreArchivo, CancellationToken ct)
    {
        var descargas = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        if (!Directory.Exists(descargas))
            descargas = Path.GetTempPath();

        var ruta = Path.Combine(descargas, nombreArchivo);
        await File.WriteAllBytesAsync(ruta, contenido, ct);

        try
        {
            Process.Start(new ProcessStartInfo(ruta) { UseShellExecute = true });
        }
        catch (Win32Exception)
        {
            // Sin visor asociado a la extensión: el archivo igual quedó en Descargas
            // y la pantalla informa la ruta. Cualquier otro fallo sí se propaga.
        }

        return ruta;
    }
}
