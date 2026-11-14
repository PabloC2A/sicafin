using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SICAFIN.Infrastructure;
using SICAFIN.Infrastructure.Persistence;

internal static class Phase4
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    internal static string Canonical => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Sicafin", "sicafin.db");
    private static SqliteConnection Open(string path, SqliteOpenMode mode) => new(new SqliteConnectionStringBuilder
    { DataSource = path, Password = RutaBaseDatos.ClaveCifrado("Development"), Mode = mode, Pooling = false }.ConnectionString);
    internal static async Task Copy(string source, string destination)
    {
        await using var a = Open(source, SqliteOpenMode.ReadOnly); await a.OpenAsync();
        await using var b = Open(destination, SqliteOpenMode.ReadWriteCreate); await b.OpenAsync();
        a.BackupDatabase(b);
        using var check = b.CreateCommand(); check.CommandText = "PRAGMA integrity_check";
        if ((string?)await check.ExecuteScalarAsync() != "ok") throw new InvalidOperationException("Respaldo inconsistente.");
        check.CommandText = "PRAGMA foreign_key_check";
        using var foreignKeys = await check.ExecuteReaderAsync();
        if (await foreignKeys.ReadAsync()) throw new InvalidOperationException("El respaldo contiene referencias rotas.");
    }
    internal static async Task<SortedDictionary<string, string>> Fingerprint(string path)
    {
        await using var db = Open(path, SqliteOpenMode.ReadOnly); await db.OpenAsync();
        using var transaction = db.BeginTransaction(deferred: true);
        var names = new List<string>();
        using (var command = db.CreateCommand())
        {
            command.Transaction = transaction; command.CommandText = "SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' ORDER BY name";
            using var reader = await command.ExecuteReaderAsync(); while (await reader.ReadAsync()) names.Add(reader.GetString(0));
        }
        var hashes = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var name in names)
        {
            using var command = db.CreateCommand(); command.Transaction = transaction; command.CommandText = "SELECT * FROM \"" + name.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
            using var reader = await command.ExecuteReaderAsync(); var rows = new List<string>();
            while (await reader.ReadAsync())
            {
                var cells = new object?[reader.FieldCount]; for (var i = 0; i < cells.Length; i++) cells[i] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                rows.Add(JsonSerializer.Serialize(cells));
            }
            rows.Sort(StringComparer.Ordinal);
            hashes[name] = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(rows)));
        }
        return hashes;
    }
    public static async Task PrepareAsync(string manifestPath, string output, int phase = 4)
    {
        SQLitePCL.Batteries_V2.Init(); Directory.CreateDirectory(output);
        var manifest = JsonNode.Parse(await File.ReadAllTextAsync(manifestPath))!;
        if (phase is not (4 or 5 or 6 or 7) || manifest["Destino"]!.GetValue<string>() != Canonical || manifest["FaseCompletada"]!.GetValue<int>() != phase - 1) throw new InvalidOperationException("Se requiere el checkpoint de la fase anterior en Desarrollo.");
        var scenario = Path.Combine(Path.GetDirectoryName(Canonical)!, "escenarios", "100-socios-v1", $"fase{phase}-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(scenario);
        var before = Path.Combine(scenario, "antes.db"); await Copy(Canonical, before);
        var current = await Fingerprint(before); var previous = await Fingerprint(manifest["Respaldo"]!.GetValue<string>());
        var different = current.Keys.Union(previous.Keys).Where(k => current.GetValueOrDefault(k) != previous.GetValueOrDefault(k)).ToArray();
        var rehearsal = Path.Combine(scenario, "ensayo.db"); await Copy(manifest["LineaBaseAntesDeFinanzas"]!.GetValue<string>(), rehearsal);
        manifest["CopiaEnsayo"] = rehearsal;
        manifest["FechaOperativaEntrega"] = DateOnly.FromDateTime(DateTime.Now).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        await File.WriteAllTextAsync(Path.Combine(output, "manifiesto-ensayo.json"), manifest.ToJsonString(Options));
        await File.WriteAllTextAsync(Path.Combine(output, "preflight.json"), JsonSerializer.Serialize(new
        { Origen = Canonical, RespaldoAntes = before, CopiaEnsayo = rehearsal, HuellasAntes = current, TablasDiferentesRespectoFase3 = different, InstalacionPermitida = different.Length == 0 }, Options));
        Console.WriteLine($"Ensayo preparado. Tablas diferentes desde fase {phase - 1}: {string.Join(", ", different)}. No se modificó Desarrollo.");
    }
    public static async Task InstallAsync(string manifestPath, string output, int phase = 4)
    {
        SQLitePCL.Batteries_V2.Init();
        using var manifest = JsonDocument.Parse(await File.ReadAllTextAsync(manifestPath));
        using var preflight = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(output, "preflight.json")));
        if (phase is not (4 or 5 or 6 or 7)) throw new InvalidOperationException("Fase no admitida.");
        using var report = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(output, $"fase{phase}-rehearsal.json")));
        using var visual = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(output, "visual", "resultado.json")));
        if (!preflight.RootElement.GetProperty("InstalacionPermitida").GetBoolean() || !report.RootElement.GetProperty("Validado").GetBoolean() || !visual.RootElement.GetProperty("Validado").GetBoolean())
            throw new InvalidOperationException("Falta validación o Desarrollo contiene cambios ajenos al checkpoint.");
        if (System.Diagnostics.Process.GetProcessesByName("SICAFIN.Desktop").Length != 0) throw new InvalidOperationException("Cierre SICAFIN antes de incorporar el checkpoint validado.");
        var expected = JsonSerializer.Deserialize<SortedDictionary<string, string>>(preflight.RootElement.GetProperty("HuellasAntes").GetRawText())!;
        var now = await Fingerprint(Canonical);
        if (expected.Count != now.Count || expected.Any(k => now.GetValueOrDefault(k.Key) != k.Value)) throw new InvalidOperationException("Desarrollo cambió mientras se preparaba el ensayo; no se reemplaza.");
        var source = manifest.RootElement.GetProperty("CopiaEnsayo").GetString()!;
        if (source != preflight.RootElement.GetProperty("CopiaEnsayo").GetString() || report.RootElement.GetProperty("Destino").GetString() != source) throw new InvalidOperationException("Copia de ensayo no corresponde al informe.");
        var safe = Path.Combine(Path.GetDirectoryName(source)!, $"fase{phase}-validada.db"); await Copy(source, safe);
        await using (var connection = Open(safe, SqliteOpenMode.ReadOnly))
        {
            await connection.OpenAsync();
            await using var db = new SicafinDbContext(new DbContextOptionsBuilder<SicafinDbContext>().UseSqlite(connection).Options);
            var savings = await db.CuentasAhorro.AsNoTracking().AsSplitQuery().Include(a => a.Movimientos).Include(a => a.Retenciones).ToListAsync();
            var ledger = await db.AsientosContables.AsNoTracking().Include(a => a.Partidas).ToListAsync();
            var turns = await db.TurnosCaja.AsNoTracking().Include(a => a.Movimientos).ToListAsync();
            var shares = await db.CuentasAporte.AsNoTracking().Include(a => a.Movimientos).ToListAsync();
            using var sharesReport = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(output, "aportes-validados.json")));
            if (Phase3.FinancialIdentity(savings, ledger, turns) != report.RootElement.GetProperty("HuellaFinanciera").GetString()
                || Phase3.ShareFingerprint(shares) != sharesReport.RootElement.GetProperty("HuellaAportes").GetString())
                throw new InvalidOperationException("La copia cambió después de validarse; no se incorpora.");
            if (phase >= 5)
            {
                using var creditReport = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(output, "creditos-validados.json")));
                if (await Phase3.CreditFingerprintAsync(db) != creditReport.RootElement.GetProperty("HuellaCreditos").GetString())
                    throw new InvalidOperationException("Los expedientes cambiaron después de validarse.");
            }
        }
        if(phase==7)
        {
            using var manual=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(output,"casos-manuales.json")));
            var hashes=await Fingerprint(safe);
            var operational=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(hashes.Where(p=>p.Key is not ("Usuarios" or "AuditoriaComandos")))));
            if(operational!=manual.RootElement.GetProperty("HuellaOperativa").GetString())throw new InvalidOperationException("Los casos manuales cambiaron después de validarse.");
        }
        await Copy(safe, Canonical);
        var copied = await Fingerprint(Canonical); var validated = await Fingerprint(safe);
        if (copied.Count != validated.Count || validated.Any(k => copied.GetValueOrDefault(k.Key) != k.Value)) throw new InvalidOperationException("La copia instalada no coincide.");
        await File.WriteAllTextAsync(Path.Combine(output, "instalacion.json"), JsonSerializer.Serialize(new
        { Validado = true, Destino = Canonical, RespaldoAntes = preflight.RootElement.GetProperty("RespaldoAntes").GetString(), CopiaValidada = safe, TablasVerificadas = copied.Count }, Options));
        Console.WriteLine($"Checkpoint fase {phase} incorporado y verificado en Desarrollo.");
    }
}
