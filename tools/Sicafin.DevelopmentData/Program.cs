using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using SICAFIN.Infrastructure;

if (args.Length == 3 && args[0] == "finalize-phase9")
{
    await Phase9.PackageAsync(args[1], args[2]); return;
}
if (args.Length == 2 && args[0] == "verify-checkpoint")
{
    await Phase9.VerifyAsync(args[1]); return;
}
if (args.Length == 3 && args[0] == "verify-checkpoint-access")
{
    await Phase9.VerifyAccessAsync(args[1], args[2]); return;
}
if (args.Length == 3 && args[0] == "restore-checkpoint")
{
    await Phase9.RestoreAsync(args[1], args[2]); return;
}
if (args.Length == 2 && args[0] == "recover-development")
{
    await Phase9.RecoverDevelopmentAsync(args[1]); return;
}

if (args.Length == 3 && args[0] == "prepare-phase8")
{
    await Phase8.PrepareAsync(args[1],args[2]); return;
}
if (args.Length == 2 && args[0] == "verify-phase8-source")
{
    await Phase8.VerifyAsync(args[1]); return;
}

if (args.Length == 3 && args[0] == "prepare-phase7")
{
    await Phase7.PrepareAsync(args[1],args[2]); return;
}
if (args.Length == 3 && args[0] == "load-phase7")
{
    await Phase7.RunAsync(args[1],args[2]); return;
}
if (args.Length == 3 && args[0] == "install-phase7")
{
    await Phase4.InstallAsync(args[1],args[2],phase:7); return;
}

if (args.Length == 3 && args[0] == "prepare-phase6")
{
    await Phase4.PrepareAsync(args[1], args[2], phase: 6); return;
}
if (args.Length == 3 && args[0] == "install-phase6")
{
    await Phase4.InstallAsync(args[1], args[2], phase: 6); return;
}
if (args.Length == 5 && args[0] == "load-phase6")
{
    await Phase3.RunAsync(args[1], args[2], args[3], args[4], includeShares: true, includeLoans: true, includeHistory: true); return;
}

if (args.Length == 3 && args[0] == "prepare-phase5")
{
    await Phase4.PrepareAsync(args[1], args[2], phase: 5); return;
}
if (args.Length == 3 && args[0] == "install-phase5")
{
    await Phase4.InstallAsync(args[1], args[2], phase: 5); return;
}
if (args.Length == 5 && args[0] == "load-phase5")
{
    await Phase3.RunAsync(args[1], args[2], args[3], args[4], includeShares: true, includeLoans: true); return;
}

if (args.Length == 3 && args[0] == "prepare-phase4")
{
    await Phase4.PrepareAsync(args[1], args[2]); return;
}
if (args.Length == 3 && args[0] == "install-phase4")
{
    await Phase4.InstallAsync(args[1], args[2]); return;
}
if (args.Length == 5 && args[0] == "load-phase4")
{
    await Phase3.RunAsync(args[1], args[2], args[3], args[4], includeShares: true); return;
}

if (args.Length == 5 && args[0] == "load-phase3")
{
    await Phase3.RunAsync(args[1], args[2], args[3], args[4]);
    return;
}

if (args.Length == 5 && args[0] == "load-phase2")
{
    await Phase2.RunAsync(args[1], args[2], args[3], args[4]);
    return;
}

if (args.Length == 4 && args[0] == "prepare-phase1")
{
    await Phase1.RunAsync(args[1], args[2], args[3]);
    return;
}

// El modo inspect-development solo inspecciona y respalda; no arranca la aplicación.
if (args.Length != 2 || args[0] != "inspect-development")
    throw new ArgumentException("Uso: inspect-development <directorio-informe>. No permite seleccionar QA ni Production.");

SQLitePCL.Batteries_V2.Init();
var sourcePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Sicafin", "sicafin.db");
if (!File.Exists(sourcePath)) throw new FileNotFoundException("No existe la base habitual de Desarrollo.", sourcePath);
var reportDirectory = Path.GetFullPath(args[1]); Directory.CreateDirectory(reportDirectory);
var backupDirectory = Path.Combine(Path.GetDirectoryName(sourcePath)!, "respaldos", "desarrollo-100-socios-fase0");
Directory.CreateDirectory(backupDirectory);
var backupPath = Path.Combine(backupDirectory, $"desarrollo-{DateTime.UtcNow:yyyyMMdd-HHmmssfff}-{Guid.NewGuid():N}.db");
var key = RutaBaseDatos.ClaveCifrado("Development");
var before = await FingerprintAsync(sourcePath);
await using var source = new SqliteConnection(Connection(sourcePath, key, SqliteOpenMode.ReadOnly));
await source.OpenAsync();
await using (var destination = new SqliteConnection(Connection(backupPath, key, SqliteOpenMode.ReadWriteCreate)))
{
    await destination.OpenAsync();
    source.BackupDatabase(destination);
}

await using var copy = new SqliteConnection(Connection(backupPath, key, SqliteOpenMode.ReadOnly));
await copy.OpenAsync();
var integrity = await RowsAsync(copy, "PRAGMA integrity_check");
if (integrity.Count != 1 || !integrity[0].ContainsValue("ok")) throw new InvalidOperationException("El respaldo no supera integrity_check.");
var foreignKeys = await RowsAsync(copy, "PRAGMA foreign_key_check");
var tables = await RowsAsync(copy, "SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' ORDER BY name");
var counts = new SortedDictionary<string, long>(StringComparer.Ordinal);
var states = new SortedDictionary<string, object>(StringComparer.Ordinal);
foreach (var table in tables)
{
    var name = table["name"]!;
    var quoted = Quote(name);
    counts[name] = Convert.ToInt64(await ScalarAsync(copy, $"SELECT COUNT(*) FROM {quoted}"), CultureInfo.InvariantCulture);
    var columns = await RowsAsync(copy, $"PRAGMA table_info({quoted})");
    if (columns.Any(c => c["name"] == "Estado"))
        states[name] = await RowsAsync(copy, $"SELECT Estado, COUNT(*) AS Cantidad FROM {quoted} GROUP BY Estado ORDER BY Estado");
}
var checks = new SortedDictionary<string, object>(StringComparer.Ordinal);
await using (var transaction = source.BeginTransaction(deferred: true))
{
    var sameCounts = true;
    foreach (var (table, count) in counts)
    {
        using var command = source.CreateCommand(); command.Transaction = transaction;
        command.CommandText = $"SELECT COUNT(*) FROM {Quote(table)}";
        sameCounts &= Convert.ToInt64(await command.ExecuteScalarAsync(), CultureInfo.InvariantCulture) == count;
    }
    checks["ConteosFuenteCoincidenConRespaldo"] = sameCounts;
}
if (counts.ContainsKey("TurnosCaja"))
{
    checks["TurnosAbiertosPorCaja"] = await RowsAsync(copy, "SELECT CajaId, COUNT(*) AS Cantidad FROM TurnosCaja WHERE Estado='Abierto' GROUP BY CajaId");
    checks["TurnosConCierreAnteriorAApertura"] = await ScalarAsync(copy, "SELECT COUNT(*) FROM TurnosCaja WHERE CierreEn IS NOT NULL AND CierreEn < AperturaEn") ?? 0L;
    checks["ResumenTurnos"] = await RowsAsync(copy, "SELECT Estado, COUNT(*) AS Cantidad, MIN(AperturaEn) AS PrimeraApertura, MAX(AperturaEn) AS UltimaApertura FROM TurnosCaja GROUP BY Estado");
}
if (counts.ContainsKey("AsientosContables"))
{
    checks["EsquemaAsientos"] = await RowsAsync(copy, "PRAGMA table_info(AsientosContables)");
    checks["TablasPartidas"] = tables.Where(t => t["name"]!.Contains("Partida", StringComparison.OrdinalIgnoreCase)).ToArray();
}
if (counts.ContainsKey("PeriodosContables")) checks["Periodos"] = await RowsAsync(copy, "SELECT * FROM PeriodosContables");
if (counts.ContainsKey("CierresContables")) checks["Cierres"] = await RowsAsync(copy, "SELECT * FROM CierresContables");
if (counts.ContainsKey("__EFMigrationsHistory")) checks["Migraciones"] = await RowsAsync(copy, "SELECT MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId");

var noKeyRejected = false;
try
{
    await using var plain = new SqliteConnection(Connection(backupPath, "", SqliteOpenMode.ReadOnly));
    await plain.OpenAsync(); await ScalarAsync(plain, "SELECT COUNT(*) FROM sqlite_master");
}
catch (SqliteException) { noKeyRejected = true; }
if (!noKeyRejected) throw new InvalidOperationException("El respaldo abre sin clave: no se acepta como respaldo cifrado.");
var after = await FingerprintAsync(sourcePath);
var report = new
{
    Entorno = "Development", Ruta = sourcePath, Respaldo = backupPath,
    OrigenAbiertoSoloLectura = true, CifradoVerificado = noKeyRejected,
    Integridad = integrity, ClavesForaneas = foreignKeys,
    Conteos = counts, Estados = states, Comprobaciones = checks,
    HuellaAntes = before, HuellaDespues = after, OrigenSinCambios = before == after,
    FechaCortePropuesta = DateOnly.FromDateTime(DateTime.Now),
    InicioHistoriaPropuesto = DateOnly.FromDateTime(DateTime.Now).AddMonths(-18),
    FechaUtc = DateTime.UtcNow
};
var reportPath = Path.Combine(reportDirectory, "inventario-desarrollo.json");
await File.WriteAllTextAsync(reportPath, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine(JsonSerializer.Serialize(new { Informe = reportPath, Respaldo = backupPath, Tablas = counts.Count, report.OrigenSinCambios, report.CifradoVerificado, ErroresIntegridadReferencial = foreignKeys.Count }));

static string Connection(string path, string password, SqliteOpenMode mode) => new SqliteConnectionStringBuilder
{
    DataSource = path, Password = password, Mode = mode, Pooling = false, ForeignKeys = true
}.ConnectionString;
static string Quote(string name) => "\"" + name.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
static async Task<string> FingerprintAsync(string path)
{
    await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
    return Convert.ToHexString(await SHA256.HashDataAsync(stream));
}
static async Task<object?> ScalarAsync(SqliteConnection connection, string sql)
{
    using var command = connection.CreateCommand(); command.CommandText = sql;
    return await command.ExecuteScalarAsync();
}
static async Task<List<Dictionary<string, string?>>> RowsAsync(SqliteConnection connection, string sql)
{
    using var command = connection.CreateCommand(); command.CommandText = sql;
    await using var reader = await command.ExecuteReaderAsync();
    var rows = new List<Dictionary<string, string?>>();
    while (await reader.ReadAsync())
    {
        var row = new Dictionary<string, string?>();
        for (var i = 0; i < reader.FieldCount; i++) row[reader.GetName(i)] = reader.IsDBNull(i) ? null : Convert.ToString(reader.GetValue(i), CultureInfo.InvariantCulture);
        rows.Add(row);
    }
    return rows;
}
