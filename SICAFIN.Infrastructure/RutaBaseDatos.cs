using Microsoft.Data.Sqlite;

namespace SICAFIN.Infrastructure;

/// <summary>
/// Ruta operativa del libro SQLite cifrado con SQLCipher: AppData/Sicafin/sicafin.db.
/// La clave de cifrado proviene de la variable de entorno SICAFIN_DB_KEY
/// (obligatoria en producción; en desarrollo/diseño DEBUG se usa una clave de respaldo).
/// </summary>
public static class RutaBaseDatos
{
    public const string ClaveRespaldoDesarrollo = "SICAFIN-DEV-LOCAL-KEY-2026";

    public static string Predeterminada()
    {
        var baseDir = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var dir = Path.Combine(baseDir, "Sicafin");
        Directory.CreateDirectory(dir);
        var db = Path.Combine(dir, "sicafin.db");

        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = db,
            Password = ClaveCifrado()
        };

        return builder.ConnectionString;
    }

    public static string ClaveCifrado()
    {
        var clave = Environment.GetEnvironmentVariable("SICAFIN_DB_KEY");
        if (!string.IsNullOrWhiteSpace(clave) && clave.Length >= 8)
            return clave;

#if DEBUG
        return ClaveRespaldoDesarrollo;
#else
        throw new InvalidOperationException(
            "La variable de entorno SICAFIN_DB_KEY es obligatoria en producción y debe tener al menos 8 caracteres.");
#endif
    }
}
