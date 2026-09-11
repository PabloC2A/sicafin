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

    static RutaBaseDatos()
    {
        SQLitePCL.Batteries_V2.Init();
    }

    private static readonly byte[] EncabezadoSqlitePlano = "SQLite format 3\0"u8.ToArray();

    public static string Predeterminada()
    {
        var baseDir = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var dir = Path.Combine(baseDir, "Sicafin");
        Directory.CreateDirectory(dir);
        var db = Path.Combine(dir, "sicafin.db");

        // Si existe un archivo anterior sin cifrar de desarrollo, eliminarlo para recrearlo limpio con SQLCipher
        LimpiarBaseDatosSinCifrarSiExiste(db);

        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = db,
            Password = ClaveCifrado()
        };

        return builder.ConnectionString;
    }

    private static void LimpiarBaseDatosSinCifrarSiExiste(string rutaDb)
    {
        if (!File.Exists(rutaDb))
            return;

        try
        {
            var fileInfo = new FileInfo(rutaDb);
            if (fileInfo.Length < 16)
                return;

            using var fs = new FileStream(rutaDb, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var buffer = new byte[16];
            int leidos = fs.Read(buffer, 0, 16);
            if (leidos == 16 && buffer.AsSpan().SequenceEqual(EncabezadoSqlitePlano))
            {
                fs.Close();
                SqliteConnection.ClearAllPools();
                File.Delete(rutaDb);
            }
        }
        catch
        {
            // Ignorar en caso de bloqueo concurrente
        }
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
