namespace SICAFIN.Aplicacion.Contabilidad;

/// <summary>Directorio local de respaldos determinado por la configuración del servidor.</summary>
public sealed class DirectorioRespaldos
{
    /// <summary>Crea la configuración de respaldo del servidor.</summary>
    public DirectorioRespaldos(string? ruta = null)
    {
        ruta = string.IsNullOrWhiteSpace(ruta)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SICAFIN", "Respaldos")
            : ruta.Trim();

        if (!Path.IsPathFullyQualified(ruta) || ruta.StartsWith(@"\\", StringComparison.Ordinal) ||
            (OperatingSystem.IsWindows() && new DriveInfo(Path.GetPathRoot(ruta)!).DriveType is not (DriveType.Fixed or DriveType.Removable)))
        {
            throw new ArgumentException("El directorio de respaldos debe estar en una unidad local.", nameof(ruta));
        }

        Ruta = Path.GetFullPath(ruta);
    }

    /// <summary>Ruta absoluta del directorio local de respaldos.</summary>
    public string Ruta { get; }
}
