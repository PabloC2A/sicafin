using System.Security.Cryptography;
using System.Diagnostics;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Infrastructure.Respaldo;

public sealed record RespaldoLocal(string Nombre, string Ruta, DateTime Fecha, long Bytes);

/// <summary>Snapshot cifrado y recuperación diferida, antes de abrir contextos en el siguiente arranque.</summary>
public sealed class GestorRespaldosLocales(string connectionString, IUsuarioActual usuario)
{
    public string BaseActual => new SqliteConnectionStringBuilder(connectionString).DataSource;
    public string Carpeta => Path.Combine(Path.GetDirectoryName(BaseActual)!, "respaldos", Path.GetFileNameWithoutExtension(BaseActual));
    public bool HayRecuperacionPendiente => File.Exists(BaseActual + ".recuperacion.json");
    public string? UltimoResultado => File.Exists(BaseActual + ".recuperacion-resultado.txt") ? File.ReadAllText(BaseActual + ".recuperacion-resultado.txt") : null;
    private sealed record Solicitud(string Archivo, string Sha256, string Usuario, DateTime Fecha);

    private void Autorizar()
    {
        if (!usuario.Autenticado || !usuario.Tiene(Permisos.AdminUsuarios))
            throw new UnauthorizedAccessException("Se requiere permiso de administración de usuarios para gestionar respaldos completos.");
    }
    public IReadOnlyList<RespaldoLocal> Listar()
    {
        Autorizar();
        return Directory.Exists(Carpeta) ? Directory.GetFiles(Carpeta, "*.db")
            .Select(p => new FileInfo(p)).OrderByDescending(f => f.CreationTimeUtc)
            .Select(f => new RespaldoLocal(f.Name, f.FullName, f.CreationTime, f.Length)).ToArray() : [];
    }
    public Task<string> CrearAsync(CancellationToken ct = default)
    {
        Autorizar();
        return Task.Run(() =>
        {
            ct.ThrowIfCancellationRequested(); Directory.CreateDirectory(Carpeta);
            var destination = Path.Combine(Carpeta, $"sicafin-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.db");
            Copiar(connectionString, BaseActual, destination);
            return destination;
        }, ct);
    }
    public Task ProgramarRecuperacionAsync(string archivo, CancellationToken ct = default)
    {
        Autorizar();
        var actor = usuario.Codigo;
        return Task.Run(() =>
        {
            ct.ThrowIfCancellationRequested();
            if (Path.GetFullPath(archivo).Equals(Path.GetFullPath(BaseActual), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Seleccione un respaldo diferente de la base en uso.");
            ComprobarCompatibilidad(connectionString, archivo, BaseActual);
            Directory.CreateDirectory(Carpeta);
            var staged = Path.Combine(Carpeta, $"recuperar-{Guid.NewGuid():N}.db");
            Copiar(connectionString, archivo, staged);
            ComprobarCompatibilidad(connectionString, staged, BaseActual);
            ct.ThrowIfCancellationRequested();
            var pending = BaseActual + ".recuperacion.json";
            var temporary = pending + "." + Guid.NewGuid().ToString("N");
            File.WriteAllText(temporary, JsonSerializer.Serialize(new Solicitud(staged, Hash(staged), actor, DateTime.UtcNow)));
            File.Move(temporary, pending, true);
        }, ct);
    }
    public void CancelarRecuperacion()
    {
        Autorizar(); File.Delete(BaseActual + ".recuperacion.json");
    }

    public static void AplicarPendiente(string connectionString)
    {
        var target = new SqliteConnectionStringBuilder(connectionString).DataSource;
        var pending = target + ".recuperacion.json";
        if (!File.Exists(pending)) return;
        if (Process.GetProcessesByName("SICAFIN.Desktop").Length > 1)
        {
            File.WriteAllText(target + ".recuperacion-resultado.txt", "Recuperación pendiente: cierre las otras ventanas de SICAFIN y vuelva a iniciar esta aplicación.");
            return;
        }
        using var exclusive = new FileStream(target + ".recuperacion.lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        try
        {
        var request = JsonSerializer.Deserialize<Solicitud>(File.ReadAllText(pending))
            ?? throw new InvalidOperationException("Solicitud de recuperación inválida.");
        var backup = target + ".antes-recuperar-" + Guid.NewGuid().ToString("N") + ".db";
        // A pending file belongs to exactly this database directory, never to an arbitrary destination.
        var allowed = Path.Combine(Path.GetDirectoryName(target)!, "respaldos", Path.GetFileNameWithoutExtension(target)) + Path.DirectorySeparatorChar;
        if (!Path.GetFullPath(request.Archivo).StartsWith(Path.GetFullPath(allowed), StringComparison.OrdinalIgnoreCase)
            || request.Sha256 != Hash(request.Archivo))
            throw new InvalidOperationException("El respaldo pendiente cambió o no pertenece a esta base.");
        ComprobarCompatibilidad(connectionString, request.Archivo, target);
        Copiar(connectionString, target, backup);
        try
        {
            Copiar(connectionString, request.Archivo, target);
            ComprobarCompatibilidad(connectionString, request.Archivo, target);
            File.Move(pending, pending + ".aplicada-" + Guid.NewGuid().ToString("N"));
        }
        catch
        {
            try { Copiar(connectionString, backup, target); }
            catch (Exception rollback) { throw new AggregateException("No se pudo recuperar la copia previa. Se detuvo el arranque para conservar los archivos de recuperación.", rollback); }
            throw;
        }
        File.WriteAllText(target + ".recuperacion-resultado.txt", "Recuperación aplicada correctamente. Copia anterior: " + backup);
        }
        catch (Exception ex) when (ex is IOException or SqliteException or InvalidOperationException or JsonException)
        {
            // An invalid pending copy must not trap the user in a startup failure loop.
            if (File.Exists(pending)) File.Move(pending, pending + ".rechazada-" + Guid.NewGuid().ToString("N"));
            File.WriteAllText(target + ".recuperacion-resultado.txt", "No se aplicó la recuperación; se conserva la base anterior. " + ex.Message);
        }
    }

    private static SqliteConnection Abrir(string template, string path, SqliteOpenMode mode)
    {
        var builder = new SqliteConnectionStringBuilder(template) { DataSource = path, Mode = mode, Pooling = false };
        var db = new SqliteConnection(builder.ConnectionString); db.Open(); return db;
    }
    internal static void Copiar(string template, string source, string destination)
    {
        using var from = Abrir(template, source, SqliteOpenMode.ReadOnly);
        using var to = Abrir(template, destination, SqliteOpenMode.ReadWriteCreate);
        from.BackupDatabase(to); Comprobar(to);
    }
    private static void Comprobar(SqliteConnection db)
    {
        using var command = db.CreateCommand(); command.CommandText = "PRAGMA integrity_check";
        if ((string?)command.ExecuteScalar() != "ok") throw new InvalidOperationException("El respaldo no supera la comprobación de integridad.");
        command.CommandText = "PRAGMA foreign_key_check";
        using var reader = command.ExecuteReader();
        if (reader.Read()) throw new InvalidOperationException("El respaldo contiene referencias rotas.");
    }
    private static SortedDictionary<string, string> Estructura(string template, string file)
    {
        using var db = Abrir(template, file, SqliteOpenMode.ReadOnly); Comprobar(db);
        using var command = db.CreateCommand();
        command.CommandText = "SELECT type || ':' || name, coalesce(sql,'') FROM sqlite_master WHERE name NOT LIKE 'sqlite_%' ORDER BY type,name";
        using var reader = command.ExecuteReader(); var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
        while (reader.Read()) result.Add(reader.GetString(0), reader.GetString(1));
        if (!result.ContainsKey("table:Usuarios") || !result.ContainsKey("table:Clientes"))
            throw new InvalidOperationException("El archivo no corresponde a una base de SICAFIN.");
        return result;
    }
    private static void ComprobarCompatibilidad(string template, string source, string target)
    {
        if (!Estructura(template, source).SequenceEqual(Estructura(template, target)))
            throw new InvalidOperationException("El respaldo pertenece a una estructura diferente. Use un respaldo de esta versión de SICAFIN.");
    }
    private static string Hash(string file) { using var stream = File.OpenRead(file); return Convert.ToHexString(SHA256.HashData(stream)); }
}
