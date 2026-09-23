using Microsoft.Data.Sqlite;

namespace SICAFIN.Infrastructure;

/// <summary>
/// Ruta operativa del libro SQLite cifrado con SQLCipher: AppData/Sicafin/{archivo}.db,
/// donde {archivo} depende del entorno (SICAFIN_ENVIRONMENT / DOTNET_ENVIRONMENT) para
/// que QA/Staging nunca compartan datos con Development ni con Production.
/// La clave de cifrado proviene de la variable de entorno SICAFIN_DB_KEY (obligatoria
/// fuera de Development; en Development se acepta una clave de respaldo conocida).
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
        var entorno = EntornoActual();
        var db = RutaArchivoParaEntorno(entorno);

        // Si existe un archivo anterior sin cifrar de desarrollo, eliminarlo para recrearlo limpio con SQLCipher
        LimpiarBaseDatosSinCifrarSiExiste(db);

        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = db,
            Password = ClaveCifrado(entorno)
        };

        return builder.ConnectionString;
    }

    /// <summary>
    /// Entorno actual leído directamente de variables de entorno (sin CLI: este método
    /// lo usa código que no recibe argv, como el arranque real de SICAFIN.Desktop).
    /// Precedencia: SICAFIN_ENVIRONMENT &gt; DOTNET_ENVIRONMENT &gt; "Development".
    /// Un valor no reconocido se trata como "Development" (no rompe el arranque).
    /// </summary>
    public static string EntornoActual()
    {
        var valor = Environment.GetEnvironmentVariable("SICAFIN_ENVIRONMENT")
            ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");

        if (string.IsNullOrWhiteSpace(valor))
            return "Development";

        var recortado = valor.Trim();
        return recortado.ToUpperInvariant() switch
        {
            "QA" => "QA",
            "STAGING" => "Staging",
            "PRODUCTION" => "Production",
            "DEVELOPMENT" => "Development",
            _ => "Development"
        };
    }

    private static string NombreArchivo(string entorno) => entorno switch
    {
        "QA" => "sicafin-qa.db",
        "Staging" => "sicafin-staging.db",
        _ => "sicafin.db"
    };

    /// <summary>
    /// Ruta del archivo SQLite para un entorno dado, creando el directorio si falta.
    /// Punto único de verdad para el nombre por entorno: la usa <see cref="Predeterminada"/>
    /// y el arranque Bootstrapper (vía DatabaseSecretResolver) para que ambos caminos
    /// separen la base de datos igual.
    /// </summary>
    public static string RutaArchivoParaEntorno(string entorno)
    {
        var baseDir = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var dir = Path.Combine(baseDir, "Sicafin");
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, NombreArchivo(entorno));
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

    public static string ClaveCifrado() => ClaveCifrado(EntornoActual());

    public static string ClaveCifrado(string entorno)
    {
        var clave = Environment.GetEnvironmentVariable("SICAFIN_DB_KEY");
        if (!string.IsNullOrWhiteSpace(clave) && clave.Length >= 8)
            return clave;

        if (string.Equals(entorno, "Development", StringComparison.OrdinalIgnoreCase))
            return ClaveRespaldoDesarrollo;

        throw new InvalidOperationException(
            $"La variable de entorno SICAFIN_DB_KEY es obligatoria en el entorno '{entorno}' y debe tener al menos 8 caracteres.");
    }
}
