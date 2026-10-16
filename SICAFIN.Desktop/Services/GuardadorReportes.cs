using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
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
    private static readonly HashSet<string> ExtensionesPermitidas =
        new(StringComparer.OrdinalIgnoreCase) { ".pdf", ".xlsx" };

    /// <summary>
    /// Nombre de archivo con marca de hora local para no sobrescribir exportaciones
    /// previas. Es hora de reloj del equipo (no fecha operativa): solo distingue archivos.
    /// </summary>
    public static string NombreUnico(string prefijo, string extension)
    {
        string extensionNormalizada = NormalizarExtension(extension);
        string prefijoSeguro = LimpiarComponenteNombre(prefijo);
        string sufijo = Guid.NewGuid().ToString("N")[..8];
        return $"{prefijoSeguro}-{DateTime.Now:yyyyMMdd-HHmmssfff}-{sufijo}{extensionNormalizada}";
    }

    public static async Task<string> GuardarYAbrirAsync(byte[] contenido, string nombreArchivo, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(contenido);
        ArgumentException.ThrowIfNullOrWhiteSpace(nombreArchivo);
        if (contenido.Length == 0)
        {
            throw new InvalidDataException("El reporte generado está vacío.");
        }

        if (!string.Equals(nombreArchivo, Path.GetFileName(nombreArchivo), StringComparison.Ordinal)
            || nombreArchivo.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            throw new ArgumentException("El nombre del reporte no es válido.", nameof(nombreArchivo));
        }

        string extension = NormalizarExtension(Path.GetExtension(nombreArchivo));
        ValidarFirma(contenido, extension);

        var descargas = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        if (!Directory.Exists(descargas))
            descargas = Path.GetTempPath();

        var ruta = Path.GetFullPath(Path.Combine(descargas, nombreArchivo));
        var rutaTemporal = Path.Combine(descargas, $".{nombreArchivo}.{Guid.NewGuid():N}.tmp");
        try
        {
            await using (var archivo = new FileStream(
                rutaTemporal, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                bufferSize: 81920, FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await archivo.WriteAsync(contenido, ct);
                await archivo.FlushAsync(ct);
            }

            File.Move(rutaTemporal, ruta, overwrite: false);
        }
        finally
        {
            if (File.Exists(rutaTemporal))
            {
                File.Delete(rutaTemporal);
            }
        }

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

    private static string NormalizarExtension(string extension)
    {
        string normalizada = "." + extension.Trim().TrimStart('.').ToLowerInvariant();
        if (!ExtensionesPermitidas.Contains(normalizada))
        {
            throw new ArgumentException("Solo se permiten reportes PDF o Excel.", nameof(extension));
        }
        return normalizada;
    }

    private static string LimpiarComponenteNombre(string prefijo)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(prefijo);
        var invalidos = Path.GetInvalidFileNameChars().ToHashSet();
        string limpio = new(prefijo.Trim()
            .Select(c => invalidos.Contains(c) || char.IsControl(c) ? '-' : c)
            .Take(80)
            .ToArray());
        limpio = limpio.Trim(' ', '.', '-');
        return string.IsNullOrWhiteSpace(limpio) ? "reporte" : limpio;
    }

    private static void ValidarFirma(byte[] contenido, string extension)
    {
        bool firmaValida = extension.Equals(".pdf", StringComparison.OrdinalIgnoreCase)
            ? contenido.AsSpan().StartsWith("%PDF-"u8)
            : contenido.Length >= 4
              && contenido[0] == 0x50 && contenido[1] == 0x4B
              && contenido[2] == 0x03 && contenido[3] == 0x04;
        if (!firmaValida)
        {
            throw new InvalidDataException("El contenido generado no coincide con el formato del reporte.");
        }
    }
}
