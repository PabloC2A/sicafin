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

        var clave = ClaveCifrado();
        AsegurarCifrado(db, clave);

        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = db,
            Password = clave
        };

        return builder.ConnectionString;
    }

    /// <summary>
    /// Si existe una base de datos previa sin cifrar (formato SQLite 3 estándar),
    /// la migra automáticamente a formato cifrado SQLCipher usando sqlcipher_export
    /// conservando una copia de seguridad en *.unencrypted.bak.
    /// </summary>
    public static void AsegurarCifrado(string rutaDb, string clave)
    {
        if (!File.Exists(rutaDb))
            return;

        var fileInfo = new FileInfo(rutaDb);
        if (fileInfo.Length < 16)
            return;

        bool esPlano = false;
        try
        {
            using var fs = new FileStream(rutaDb, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var buffer = new byte[16];
            int leidos = fs.Read(buffer, 0, 16);
            if (leidos == 16 && buffer.AsSpan().SequenceEqual(EncabezadoSqlitePlano))
            {
                esPlano = true;
            }
        }
        catch
        {
            return;
        }

        if (!esPlano)
            return;

        var dir = Path.GetDirectoryName(rutaDb) ?? string.Empty;
        var tempEncrypted = Path.Combine(dir, $"sicafin_enc_{Guid.NewGuid():N}.db");
        var backupPlain = Path.Combine(dir, "sicafin.db.unencrypted.bak");

        try
        {
            var plainConnStr = new SqliteConnectionStringBuilder { DataSource = rutaDb }.ConnectionString;
            using (var conn = new SqliteConnection(plainConnStr))
            {
                conn.Open();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = $"ATTACH DATABASE '{tempEncrypted.Replace("'", "''")}' AS encrypted KEY '{clave.Replace("'", "''")}';";
                cmd.ExecuteNonQuery();
                cmd.CommandText = "SELECT sqlcipher_export('encrypted');";
                cmd.ExecuteNonQuery();
                cmd.CommandText = "DETACH DATABASE encrypted;";
                cmd.ExecuteNonQuery();
            }

            SqliteConnection.ClearAllPools();

            if (File.Exists(backupPlain))
                File.Delete(backupPlain);

            File.Move(rutaDb, backupPlain);
            File.Move(tempEncrypted, rutaDb);
        }
        catch
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(tempEncrypted))
            {
                try { File.Delete(tempEncrypted); } catch { }
            }
            throw;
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
