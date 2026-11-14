using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using MediatR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Creditos;
using SICAFIN.Infrastructure;
using SICAFIN.Infrastructure.Persistence;

/// <summary>Encrypted, local Development checkpoints. Never selects QA or Production.</summary>
internal static class Phase9
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    private static string Root => Path.Combine(Path.GetDirectoryName(Phase4.Canonical)!, "escenarios", "100-socios-v1");
    private static readonly string[] Files = ["sicafin.db", "credenciales-locales.json", "manifiesto.json", "huellas-tablas.json", "estructura.json", "conteos.json", "conciliacion.json", "casos-manuales.json", "ahorros.json", "creditos.json", "aportes.json", "RECUPERAR.md"];

    public static async Task PackageAsync(string manifestPath, string destination)
    {
        SQLitePCL.Batteries_V2.Init();
        var manifest = JsonNode.Parse(await File.ReadAllTextAsync(manifestPath))!;
        if (manifest["Entorno"]?.GetValue<string>() != "Development"
            || manifest["Destino"]?.GetValue<string>() != Phase4.Canonical
            || manifest["FaseCompletada"]?.GetValue<int>() is not (8 or 9))
            throw new InvalidOperationException("Se requiere el escenario de Desarrollo validado en fase 8 o 9.");
        destination = UnderRoot(destination);
        var before = await Phase4.Fingerprint(Phase4.Canonical);
        Equal(before, await Phase4.Fingerprint(manifest["Respaldo"]!.GetValue<string>()));
        var credentials = Path.Combine(Root, "credenciales-locales.json");
        if (Directory.Exists(destination))
        {
            await VerifyAsync(destination);
            Equal(before, await Phase4.Fingerprint(Path.Combine(destination, "sicafin.db")));
            if (await Hash(credentials) != await Hash(Path.Combine(destination, "credenciales-locales.json")))
                throw new InvalidOperationException("Las credenciales cambiaron: use otro directorio de entrega.");
            Console.WriteLine("Checkpoint existente reconocido; ninguna fila fue regenerada.");
            return;
        }
        // Build privately first; a partial package is never published as a valid checkpoint.
        var staging = destination + ".preparando-" + Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(staging);
        await Phase4.Copy(Phase4.Canonical, Path.Combine(staging, "sicafin.db"));
        Equal(before, await Phase4.Fingerprint(Path.Combine(staging, "sicafin.db")));
        File.Copy(credentials, Path.Combine(staging, "credenciales-locales.json"));
        var maps = new Dictionary<string, string>
        {
            ["casos-manuales.json"] = "MapaCasosManuales", ["ahorros.json"] = "MapaAhorrosActual",
            ["creditos.json"] = "MapaCreditosActual", ["aportes.json"] = "MapaAportesActual"
        };
        foreach (var (name, property) in maps)
            File.Copy(manifest[property]!.GetValue<string>(), Path.Combine(staging, name));
        await Write(staging, "manifiesto.json", new
        {
            Version = "100-socios-v1", FaseCompletada = 9, Entorno = "Development",
            FechaCorteAhorros = manifest["FechaCortePropuesta"]?.GetValue<string>(),
            FechaCorteCreditos = manifest["CortePlanCreditos"]?.GetValue<string>(),
            Base = "sicafin.db", Credenciales = "credenciales-locales.json", CasosManuales = "casos-manuales.json",
            ConteosEsperados = manifest["Conteos"]?.DeepClone(), RespaldoCifrado = true
        });
        await Write(staging, "huellas-tablas.json", before);
        var (counts, schema) = await Inspect(Path.Combine(staging, "sicafin.db"));
        await Write(staging, "conteos.json", counts);
        await Write(staging, "estructura.json", schema);
        await Write(staging, "conciliacion.json", await Reconcile(Path.Combine(staging, "sicafin.db")));
        await File.WriteAllTextAsync(Path.Combine(staging, "RECUPERAR.md"), """
            # Checkpoint local: 100 socios, fase 9

            Contiene la base cifrada, las credenciales locales y los mapas con nombres e identidades.
            Conservar la carpeta completa. Los importes y las fechas representan el corte del manifiesto.
            Usa el SDK fijado por global.json (10.0.404), desde la raíz del repositorio:

            ```powershell
            dotnet run --project tools/Sicafin.DevelopmentData --no-build -- verify-checkpoint '<carpeta-del-checkpoint>'
            dotnet run --project tools/Sicafin.DevelopmentData --no-build -- restore-checkpoint '<carpeta-del-checkpoint>' '<AppData>\Sicafin\escenarios\100-socios-v1\mi-ensayo\sicafin.db'
            ```

            restore-checkpoint exige un destino nuevo dentro de escenarios/100-socios-v1: nunca sobrescribe.
            Para recuperar la base habitual, cerrar SICAFIN.Desktop y ejecutar explícitamente:

            ```powershell
            dotnet run --project tools/Sicafin.DevelopmentData --no-build -- recover-development '<carpeta-del-checkpoint>'
            ```

            recover-development restaura exclusivamente Desarrollo, conserva antes una copia de la base
            y credenciales actuales y revierte si falla la sustitución. QA no interviene.
            Verifica hashes, integridad, referencias y las tablas antes de instalar. No borres los respaldos previos.
            La base necesita la misma clave de Development resuelta por la aplicación; la clave no se exporta.
            Las credenciales están únicamente en credenciales-locales.json. Nunca subir esta carpeta a Git.
            Los ocho casos manuales siguen pendientes. Las verificaciones repetidas no generan datos.
            Guardar CRON no ejecuta un planificador; los devengos mensuales no generan asiento propio.
            El registro manual de resúmenes anuales y la pantalla de respaldo siguen pendientes.
            """);
        var hashes = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in Files) hashes[file] = await Hash(Path.Combine(staging, file));
        await Write(staging, "checksums.json", hashes);
        await VerifyAsync(staging);
        Equal(before, await Phase4.Fingerprint(Phase4.Canonical));
        Directory.Move(staging, destination);
        Console.WriteLine($"Entrega cifrada creada y verificada: {counts.Count} tablas; Desarrollo intacto.");
    }

    public static async Task VerifyAsync(string folder)
    {
        SQLitePCL.Batteries_V2.Init();
        var expected = await Read<SortedDictionary<string, string>>(folder, "checksums.json");
        if (!expected.Keys.Order(StringComparer.Ordinal).SequenceEqual(Files.Order(StringComparer.Ordinal)))
            throw new InvalidOperationException("El índice del checkpoint está incompleto o contiene archivos no admitidos.");
        foreach (var name in Files)
            if (!File.Exists(Path.Combine(folder, name)) || expected[name] != await Hash(Path.Combine(folder, name)))
                throw new InvalidOperationException("Archivo ausente o alterado: " + name);
        var manifest = JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(folder, "manifiesto.json")))!;
        if (manifest["Entorno"]?.GetValue<string>() != "Development" || manifest["FaseCompletada"]?.GetValue<int>() != 9)
            throw new InvalidOperationException("El checkpoint no corresponde a Desarrollo fase 9.");
        var path = Path.Combine(folder, "sicafin.db");
        Equal(await Read<SortedDictionary<string, string>>(folder, "huellas-tablas.json"), await Phase4.Fingerprint(path));
        var (counts, schema) = await Inspect(path);
        Equal(await Read<SortedDictionary<string, long>>(folder, "conteos.json"), counts);
        Equal(await Read<SortedDictionary<string, string>>(folder, "estructura.json"), schema);
        var reconciliation = JsonSerializer.Serialize(await Reconcile(path), Options);
        if (reconciliation != await File.ReadAllTextAsync(Path.Combine(folder, "conciliacion.json")))
            throw new InvalidOperationException("La conciliación no coincide con el checkpoint.");
        Console.WriteLine("Checkpoint válido: cifrado, integridad, referencias, estructura, datos y archivos verificados.");
    }

    public static async Task RestoreAsync(string folder, string destination)
    {
        destination = UnderRoot(destination);
        // Refuse even an existing empty destination; this command is deliberately non-destructive.
        if (File.Exists(destination) || Directory.Exists(destination) || File.Exists(destination + "-wal") || File.Exists(destination + "-shm"))
            throw new InvalidOperationException("La recuperación de ensayo requiere un archivo de destino nuevo.");
        await VerifyAsync(folder);
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        await Phase4.Copy(Path.Combine(folder, "sicafin.db"), destination);
        Equal(await Read<SortedDictionary<string, string>>(folder, "huellas-tablas.json"), await Phase4.Fingerprint(destination));
        var (_, schema) = await Inspect(destination);
        Equal(await Read<SortedDictionary<string, string>>(folder, "estructura.json"), schema);
        Console.WriteLine("Copia recuperada: mismas identidades, saldos, estructura y registros; sin insertar datos.");
    }

    public static async Task VerifyAccessAsync(string folder, string output)
    {
        var sourceBefore = await Phase4.Fingerprint(Phase4.Canonical);
        var copy = Path.Combine(Root, "accesos-restaurados-" + Guid.NewGuid().ToString("N"), "sicafin.db");
        await RestoreAsync(folder, copy);
        var before = await Phase4.Fingerprint(copy);
        var moneyBefore = JsonSerializer.Serialize(await Reconcile(copy), Options);
        var credentials = await Read<Dictionary<string, string>>(folder, "credenciales-locales.json");
        if (credentials.Count != 8 || !credentials.ContainsKey("admin"))
            throw new InvalidOperationException("Se requieren los ocho accesos del escenario.");
        Directory.CreateDirectory(output);
        var results = new List<object>();
        using (var boot = Bootstrapper.Iniciar(["--environment", "Development", "--Serilog:MinimumLevel:Default", "Warning"],
                   rutaDbOverride: copy, claveDbOverride: RutaBaseDatos.ClaveCifrado("Development"), rutaLogsOverride: Path.Combine(output, "logs")))
        {
            foreach (var (actor, password) in credentials)
            {
                using var scope = boot.Services.CreateScope();
                var result = await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new AutenticarUsuario(actor, password));
                if (!result.EsExitoso) throw new InvalidOperationException("Acceso rechazado en copia recuperada: " + actor);
                results.Add(new { Usuario = actor, Rol = result.Valor.Rol, AccesoCorrecto = true });
            }
        }
        var after = await Phase4.Fingerprint(copy);
        var changed = before.Keys.Union(after.Keys).Where(k => before.GetValueOrDefault(k) != after.GetValueOrDefault(k)).ToArray();
        if (changed.Any(k => k is not ("Usuarios" or "AuditoriaComandos"))
            || moneyBefore != JsonSerializer.Serialize(await Reconcile(copy), Options))
            throw new InvalidOperationException("La autenticación modificó datos ajenos a usuarios y auditoría.");
        Equal(sourceBefore, await Phase4.Fingerprint(Phase4.Canonical));
        await Write(output, "resultado.json", new
        {
            Validado = true, CopiaRecuperada = copy, Usuarios = results, TablasComparadas = before.Count,
            TablasModificadasSoloEnCopia = changed, ConciliacionSinCambios = true, DesarrolloSinCambios = true,
            CasosManualesSinConsumir = true, ContraseñasNoIncluidasEnInforme = true
        });
        Console.WriteLine("Ocho accesos correctos sobre la copia recuperada; contabilidad y Desarrollo intactos.");
    }

    public static async Task RecoverDevelopmentAsync(string folder)
    {
        await VerifyAsync(folder);
        RejectLinks(Phase4.Canonical);
        if (Process.GetProcessesByName("SICAFIN.Desktop").Length != 0)
            throw new InvalidOperationException("Cierre SICAFIN.Desktop antes de recuperar Desarrollo.");
        var current = await Phase4.Fingerprint(Phase4.Canonical);
        var safety = Path.Combine(Root, "antes-de-recuperar-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(safety);
        await Phase4.Copy(Phase4.Canonical, Path.Combine(safety, "sicafin.db"));
        Equal(current, await Phase4.Fingerprint(Path.Combine(safety, "sicafin.db")));
        var credentials = Path.Combine(Root, "credenciales-locales.json");
        var hadCredentials = File.Exists(credentials);
        if (hadCredentials) File.Copy(credentials, Path.Combine(safety, "credenciales-locales.json"));
        Equal(current, await Phase4.Fingerprint(Phase4.Canonical));
        try
        {
            await Phase4.Copy(Path.Combine(folder, "sicafin.db"), Phase4.Canonical);
            Equal(await Read<SortedDictionary<string, string>>(folder, "huellas-tablas.json"), await Phase4.Fingerprint(Phase4.Canonical));
            File.Copy(Path.Combine(folder, "credenciales-locales.json"), credentials, true);
        }
        catch
        {
            await Phase4.Copy(Path.Combine(safety, "sicafin.db"), Phase4.Canonical);
            if (hadCredentials) File.Copy(Path.Combine(safety, "credenciales-locales.json"), credentials, true);
            throw;
        }
        Console.WriteLine("Desarrollo recuperado. Respaldo anterior: " + safety);
    }

    private static string UnderRoot(string path)
    {
        var full = Path.GetFullPath(path);
        if (!full.StartsWith(Path.GetFullPath(Root) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Destino fuera del directorio local del escenario de Desarrollo.");
        RejectLinks(full);
        return full;
    }

    private static void RejectLinks(string full)
    {
        // LinkTarget also detects a dangling file link, for which File.Exists returns false.
        if (new FileInfo(full).LinkTarget is not null)
            throw new InvalidOperationException("No se admiten archivos de destino enlazados.");
        // Resolve reparse points defensively: a junction must not redirect a restore into another database.
        for (var dir = new DirectoryInfo(Path.GetDirectoryName(full)!); dir != null; dir = dir.Parent)
            if (dir.Exists && dir.Attributes.HasFlag(FileAttributes.ReparsePoint))
                throw new InvalidOperationException("No se admiten destinos con enlaces o uniones de directorios.");
    }

    private static async Task<(SortedDictionary<string, long>, SortedDictionary<string, string>)> Inspect(string path)
    {
        var header = new byte[16];
        await using (var stream = File.OpenRead(path)) await stream.ReadExactlyAsync(header);
        if (Encoding.ASCII.GetString(header).StartsWith("SQLite format 3", StringComparison.Ordinal))
            throw new InvalidOperationException("Se esperaba un respaldo cifrado.");
        await using var db = new SqliteConnection(new SqliteConnectionStringBuilder
        { DataSource = path, Password = RutaBaseDatos.ClaveCifrado("Development"), Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ConnectionString);
        await db.OpenAsync();
        using var command = db.CreateCommand();
        command.CommandText = "PRAGMA integrity_check";
        if ((string?)await command.ExecuteScalarAsync() != "ok") throw new InvalidOperationException("Integridad incorrecta.");
        command.CommandText = "PRAGMA foreign_key_check";
        using (var reader = await command.ExecuteReaderAsync())
            if (await reader.ReadAsync()) throw new InvalidOperationException("Referencias rotas.");
        var schema = new SortedDictionary<string, string>(StringComparer.Ordinal);
        command.CommandText = "SELECT type || ':' || name, coalesce(sql,'') FROM sqlite_master WHERE name NOT LIKE 'sqlite_%' ORDER BY type,name";
        using (var reader = await command.ExecuteReaderAsync())
            while (await reader.ReadAsync()) schema.Add(reader.GetString(0), reader.GetString(1));
        var counts = new SortedDictionary<string, long>(StringComparer.Ordinal);
        foreach (var table in schema.Keys.Where(k => k.StartsWith("table:", StringComparison.Ordinal)))
        {
            var name = table[6..];
            command.CommandText = "SELECT COUNT(*) FROM \"" + name.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
            counts.Add(name, (long)(await command.ExecuteScalarAsync())!);
        }
        return (counts, schema);
    }

    private static void Equal<T>(SortedDictionary<string, T> expected, SortedDictionary<string, T> actual)
    {
        var differences = expected.Keys.Union(actual.Keys, StringComparer.Ordinal)
            .Where(key => !expected.TryGetValue(key, out var value) || !actual.TryGetValue(key, out var other)
                || !EqualityComparer<T>.Default.Equals(value, other)).ToArray();
        if (differences.Length != 0)
            throw new InvalidOperationException("Diferencias en el checkpoint: " + string.Join(", ", differences));
    }
    private static async Task<object> Reconcile(string path)
    {
        await using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        { DataSource = path, Password = RutaBaseDatos.ClaveCifrado("Development"), Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ConnectionString);
        await using var db = new SicafinDbContext(new DbContextOptionsBuilder<SicafinDbContext>().UseSqlite(connection).Options);
        var accounts = await db.CuentasAhorro.AsNoTracking().Include(a => a.Movimientos).ToListAsync();
        var ledger = await db.AsientosContables.AsNoTracking().Include(a => a.Partidas).ToListAsync();
        var turns = await db.TurnosCaja.AsNoTracking().ToListAsync();
        var shares = await db.CuentasAporte.AsNoTracking().ToListAsync();
        var loans = await db.Creditos.AsNoTracking().ToListAsync();
        if (accounts.Count != 100 || shares.Count != 60 || loans.Count != 70 || await db.Clientes.CountAsync() != 100)
            throw new InvalidOperationException("El tamaño del escenario no corresponde a los cien socios.");
        foreach (var account in accounts)
        {
            decimal running = 0;
            foreach (var movement in account.Movimientos.OrderBy(v => v.Fecha).ThenBy(v => v.Id))
            {
                running += movement.Tipo.EsCredito() ? movement.Monto : -movement.Monto;
                if (running != movement.SaldoPosterior || !ledger.Any(a => a.GrupoTransaccionId == movement.OperacionId))
                    throw new InvalidOperationException("Movimiento sin asiento o saldo corriente incorrecto.");
            }
            if (running != account.Saldo) throw new InvalidOperationException("Saldo de ahorro incoherente.");
        }
        if (ledger.Any(a => a.Partidas.Sum(p => p.Debe) != a.Partidas.Sum(p => p.Haber)))
            throw new InvalidOperationException("Existe un asiento desbalanceado.");
        var cash = ledger.SelectMany(a => a.Partidas).Where(p => p.CuentaCodigo == "1.1.01.05.01").Sum(p => p.Debe - p.Haber);
        if (cash != turns.Where(t => t.EstaAbierto).Sum(t => t.SaldoSistema))
            throw new InvalidOperationException("El efectivo no concilia con los turnos abiertos.");
        return new
        {
            Validado = true, Socios = await db.Clientes.CountAsync(), CuentasAhorro = accounts.Count,
            CuentasAporte = shares.Count, Creditos = loans.Count, Asientos = ledger.Count,
            Partidas = ledger.Sum(a => a.Partidas.Count), Debe = ledger.Sum(a => a.Partidas.Sum(p => p.Debe)),
            Haber = ledger.Sum(a => a.Partidas.Sum(p => p.Haber)), SaldoAhorros = accounts.Sum(a => a.Saldo),
            CapitalSocial = shares.Sum(a => a.Total), ExcedentesPendientes = shares.Sum(a => a.ExcedentePorPagar),
            CapitalCreditoActivo = loans.Where(c => c.Estado == EstadoCredito.Activo).Sum(c => c.SaldoCapital),
            EfectivoCajas = cash, TurnosAbiertos = turns.Count(t => t.EstaAbierto),
            EstadosCreditos = loans.GroupBy(c => c.Estado.ToString()).OrderBy(g => g.Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count()),
            AhorrosConLibroConciliado = true, AsientosBalanceados = true
        };
    }
    private static async Task<string> Hash(string path)
    {
        await using var stream = File.OpenRead(path);
        return Convert.ToHexString(await SHA256.HashDataAsync(stream));
    }
    private static async Task<T> Read<T>(string folder, string name) => JsonSerializer.Deserialize<T>(await File.ReadAllTextAsync(Path.Combine(folder, name)))!;
    private static Task Write<T>(string folder, string name, T value) => File.WriteAllTextAsync(Path.Combine(folder, name), JsonSerializer.Serialize(value, Options));
}
