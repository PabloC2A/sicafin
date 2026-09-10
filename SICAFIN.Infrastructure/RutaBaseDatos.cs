namespace SICAFIN.Infrastructure;

/// <summary>
/// Ruta operativa del libro SQLite: AppData/Sicafin/sicafin.db con WAL.
/// Evita el sicafin.db relativo junto al ejecutable (se perdía al reinstalar).
/// </summary>
public static class RutaBaseDatos
{
    public static string Predeterminada()
    {
        var baseDir = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var dir = Path.Combine(baseDir, "Sicafin");
        Directory.CreateDirectory(dir);
        var db = Path.Combine(dir, "sicafin.db");
        return $"Data Source={db}";
    }

    public static string Respaldo(string origenDb, string destinoDir)
    {
        Directory.CreateDirectory(destinoDir);
        var nombre = $"sicafin-{DateTime.UtcNow:yyyyMMdd-HHmmss}.db";
        return Path.Combine(destinoDir, nombre);
    }
}
