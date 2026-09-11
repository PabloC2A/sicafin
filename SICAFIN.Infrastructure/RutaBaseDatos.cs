namespace SICAFIN.Infrastructure;

/// <summary>
/// Ruta operativa del libro SQLite cifrado con SQLCipher: AppData/Sicafin/sicafin.db.
/// La clave de cifrado proviene de la variable de entorno SICAFIN_DB_KEY
/// (obligatoria en producción; en desarrollo se usa una clave de respaldo).
/// </summary>
public static class RutaBaseDatos
{
    public static string Predeterminada()
    {
        var baseDir = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var dir = Path.Combine(baseDir, "Sicafin");
        Directory.CreateDirectory(dir);
        var db = Path.Combine(dir, "sicafin.db");
        return $"Data Source={db};Password={ClaveCifrado()}";
    }

    public static string ClaveCifrado()
    {
        var clave = Environment.GetEnvironmentVariable("SICAFIN_DB_KEY");
        if (!string.IsNullOrWhiteSpace(clave) && clave.Length >= 8)
            return clave;
        throw new InvalidOperationException(
            "La variable de entorno SICAFIN_DB_KEY no está definida o tiene menos de 8 caracteres.");
    }
}
