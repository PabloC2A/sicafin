using System;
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
        catch
        {
            // Si no hay visor asociado, el archivo igual quedó en Descargas.
        }

        return ruta;
    }
}
