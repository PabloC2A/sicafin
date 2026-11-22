using System.Security.Cryptography;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Respaldo;

public sealed record RespaldoLocal(string Nombre, string Ruta, DateTime Fecha, long Bytes);

/// <summary>Snapshot cifrado y recuperación diferida, antes de abrir contextos en el siguiente arranque.</summary>
public sealed class GestorRespaldosLocales(
    string connectionString,
    IUsuarioActual usuario,
    Func<string, string, CancellationToken, Task<Resultado<SesionDto>>>? autenticar = null,
    IValidacionSesionActual? validacionSesion = null)
{
    public string BaseActual => new SqliteConnectionStringBuilder(connectionString).DataSource;
    public string Carpeta => Path.Combine(Path.GetDirectoryName(BaseActual)!, "respaldos", Path.GetFileNameWithoutExtension(BaseActual));
    public bool HayRecuperacionPendiente => File.Exists(BaseActual + ".recuperacion.json");
    public string? UltimoResultado => File.Exists(BaseActual + ".recuperacion-resultado.txt") ? File.ReadAllText(BaseActual + ".recuperacion-resultado.txt") : null;
    private static readonly TimeSpan VigenciaRecuperacion = TimeSpan.FromMinutes(15);
    private const string MigracionBusqueda = "20261121190000_IndiceBusquedaParcialDeSocios";
    private const string MigracionRecibos = "20261121200000_RecibosCajaRemota";
    private sealed record Solicitud(string Archivo, string Sha256, Guid UsuarioId, string Usuario, Guid RolId, Guid Revision, DateTime Fecha);
    private sealed record Manifiesto(Solicitud Solicitud, byte[] Firma);

    private void Autorizar()
    {
        if (!usuario.Autenticado || !usuario.Tiene(Permisos.AdminUsuarios))
            throw new UnauthorizedAccessException("Se requiere permiso de administración de usuarios para gestionar respaldos completos.");
    }

    private async Task AutorizarVersionAsync(long? version, CancellationToken ct)
    {
        Autorizar();
        if (version is { } esperada && validacionSesion is not null && !await validacionSesion.SigueVigenteAsync(esperada, ct))
            throw new UnauthorizedAccessException("La sesión perdió vigencia. Vuelva a ingresar.");
    }

    public IReadOnlyList<RespaldoLocal> Listar()
    {
        Autorizar();
        return Directory.Exists(Carpeta) ? Directory.GetFiles(Carpeta, "*.db")
            .Select(p => new FileInfo(p))
            .Where(f => !f.Name.StartsWith("recuperar-", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(f => f.CreationTimeUtc)
            .Select(f => new RespaldoLocal(f.Name, f.FullName, f.CreationTime, f.Length)).ToArray() : [];
    }
    public async Task<string> CrearAsync(CancellationToken ct = default)
    {
        var version = validacionSesion?.Version;
        await AutorizarVersionAsync(version, ct);
        return await Task.Run(async () =>
        {
            ct.ThrowIfCancellationRequested();
            Directory.CreateDirectory(Carpeta);
            var destination = Path.Combine(Carpeta, $"sicafin-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.db");
            var temporal = destination + ".temporal";
            try
            {
                Copiar(connectionString, BaseActual, temporal);
                await AutorizarVersionAsync(version, ct);
                ct.ThrowIfCancellationRequested();
                File.Move(temporal, destination);
                return destination;
            }
            finally { File.Delete(temporal); }
        }, ct);
    }
    public async Task ProgramarRecuperacionAsync(string archivo, string clave, CancellationToken ct = default)
    {
        var version = validacionSesion?.Version;
        await AutorizarVersionAsync(version, ct);
        var actor = usuario.Codigo;
        if (autenticar is null || string.IsNullOrWhiteSpace(clave))
            throw new UnauthorizedAccessException("Ingrese su contraseña actual para confirmar esta recuperación.");
        if (HayRecuperacionPendiente)
            throw new InvalidOperationException("Ya hay una recuperación pendiente. Cancélela antes de preparar otra.");
        var acceso = await autenticar(actor, clave, ct);
        if (!acceso.EsExitoso || !string.Equals(acceso.Valor.Codigo, actor, StringComparison.Ordinal)
            || !acceso.Valor.Permisos.Contains(Permisos.AdminUsuarios, StringComparer.OrdinalIgnoreCase))
            throw new UnauthorizedAccessException("No se pudo confirmar su identidad. Verifique su contraseña y sus permisos.");

        var identidad = acceso.Valor;
        await Task.Run(async () =>
        {
            ct.ThrowIfCancellationRequested();
            if (Path.GetFullPath(archivo).Equals(Path.GetFullPath(BaseActual), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Seleccione un respaldo diferente de la base en uso.");
            Directory.CreateDirectory(Carpeta);
            var nombre = $"recuperar-{Guid.NewGuid():N}.db";
            var staged = Path.Combine(Carpeta, nombre);
            var pending = BaseActual + ".recuperacion.json";
            var temporary = pending + "." + Guid.NewGuid().ToString("N");
            bool publicado = false;
            try
            {
                Copiar(connectionString, archivo, staged);
                await PrepararCopiaCompatibleAsync(staged, ct);
                using (var respaldo = Abrir(connectionString, staged, SqliteOpenMode.ReadOnly))
                    ComprobarTurnosCerrados(respaldo, "El respaldo contiene turnos de caja abiertos.");
                var solicitud = new Solicitud(nombre, Hash(staged), identidad.UsuarioId, identidad.Codigo,
                    identidad.RolId, identidad.RevisionSeguridad, identidad.AutenticadoEn);
                // El estado de la cuenta y los turnos quedan estables hasta publicar el marcador.
                using var exclusivo = BloquearRecuperacion(BaseActual);
                using var db = Abrir(connectionString, BaseActual, SqliteOpenMode.ReadWrite);
                using var transaccion = db.BeginTransaction(deferred: false);
                ComprobarSolicitud(db, solicitud, transaccion);
                var firmado = new Manifiesto(solicitud, Firmar(connectionString, BaseActual, solicitud));
                File.WriteAllBytes(temporary, JsonSerializer.SerializeToUtf8Bytes(firmado));
                Autorizar();
                if (validacionSesion?.Version != version || !string.Equals(actor, usuario.Codigo, StringComparison.Ordinal))
                    throw new UnauthorizedAccessException("La sesión cambió durante la preparación de la recuperación.");
                ct.ThrowIfCancellationRequested();
                if (File.Exists(pending))
                    throw new InvalidOperationException("Ya hay una recuperación pendiente. Cancélela antes de preparar otra.");
                File.Move(temporary, pending);
                publicado = true;
            }
            finally
            {
                if (!publicado)
                {
                    File.Delete(temporary);
                    File.Delete(staged);
                }
            }
        }, ct);
    }
    public async Task CancelarRecuperacionAsync(CancellationToken ct = default)
    {
        var version = validacionSesion?.Version;
        await AutorizarVersionAsync(version, ct);
        using var exclusivo = BloquearRecuperacion(BaseActual);
        ct.ThrowIfCancellationRequested();
        File.Delete(BaseActual + ".recuperacion.json");
    }

    public static void AplicarPendiente(string connectionString, AccesoExclusivoBase acceso)
    {
        var target = new SqliteConnectionStringBuilder(connectionString).DataSource;
        if (!acceso.Protege(target))
            throw new InvalidOperationException("La recuperación requiere acceso exclusivo a la base de destino.");
        var pending = target + ".recuperacion.json";
        if (!File.Exists(pending)) return;
        using var exclusive = IntentarBloquearRecuperacion(target);
        if (exclusive is null) return;
        if (!File.Exists(pending)) return;
        try
        {
            if (new FileInfo(pending).Length > 4096)
                throw new InvalidOperationException("La autorización de la recuperación no es válida.");
            var manifiesto = JsonSerializer.Deserialize<Manifiesto>(File.ReadAllBytes(pending));
            if (manifiesto?.Solicitud is not { } solicitud || manifiesto.Firma is null ||
                !CryptographicOperations.FixedTimeEquals(manifiesto.Firma, Firmar(connectionString, target, solicitud)))
                throw new InvalidOperationException("La autorización de la recuperación no es válida.");

            if (string.IsNullOrEmpty(solicitud.Archivo) || Path.GetFileName(solicitud.Archivo) != solicitud.Archivo
                || !solicitud.Archivo.StartsWith("recuperar-", StringComparison.Ordinal)
                || !solicitud.Archivo.EndsWith(".db", StringComparison.Ordinal))
                throw new InvalidOperationException("El respaldo pendiente no pertenece a esta base.");
            var staged = Path.Combine(Path.GetDirectoryName(target)!, "respaldos", Path.GetFileNameWithoutExtension(target), solicitud.Archivo);
            if (new FileInfo(staged).LinkTarget is not null || solicitud.Sha256 != Hash(staged))
                throw new InvalidOperationException("El respaldo pendiente cambió después de confirmar la recuperación.");

            using (var actual = Abrir(connectionString, target, SqliteOpenMode.ReadOnly))
                ComprobarSolicitud(actual, solicitud);
            using (var respaldo = Abrir(connectionString, staged, SqliteOpenMode.ReadOnly))
                ComprobarTurnosCerrados(respaldo, "El respaldo contiene turnos de caja abiertos.");

            ComprobarCompatibilidad(connectionString, staged, target);
            var backup = target + ".antes-recuperar-" + Guid.NewGuid().ToString("N") + ".db";
            Copiar(connectionString, target, backup);
            try
            {
                Copiar(connectionString, staged, target);
                ComprobarCompatibilidad(connectionString, staged, target);
                File.Move(pending, pending + ".aplicada-" + Guid.NewGuid().ToString("N"));
            }
            catch
            {
                try { Copiar(connectionString, backup, target); }
                catch (Exception rollback) { throw new AggregateException("No se pudo recuperar la copia previa. Se detuvo el arranque para conservar los archivos de recuperación.", rollback); }
                throw;
            }
            InformarResultado(target, "Recuperación aplicada correctamente. Copia anterior: " + backup);
        }
        catch (Exception ex) when (ex is IOException or SqliteException or InvalidOperationException or JsonException)
        {
            // An invalid pending copy must not trap the user in a startup failure loop.
            if (File.Exists(pending)) File.Move(pending, pending + ".rechazada-" + Guid.NewGuid().ToString("N"));
            InformarResultado(target, "No se aplicó la recuperación; se conserva la base anterior. " + ex.Message);
        }
    }

    private static void InformarResultado(string target, string mensaje)
    {
        try { File.WriteAllText(target + ".recuperacion-resultado.txt", mensaje); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning("No se pudo guardar el aviso de recuperación de SICAFIN: {0}", ex.Message);
        }
    }

    private static FileStream BloquearRecuperacion(string target) =>
        new(target + ".recuperacion.lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);

    private static FileStream? IntentarBloquearRecuperacion(string target)
    {
        try { return BloquearRecuperacion(target); }
        catch (IOException) { return null; }
    }

    private static byte[] Firmar(string template, string target, Solicitud solicitud)
    {
        var clave = new SqliteConnectionStringBuilder(template).Password;
        if (string.IsNullOrEmpty(clave))
            throw new InvalidOperationException("La recuperación requiere una base cifrada.");
        var claveDb = Encoding.UTF8.GetBytes(clave);
        var claveFirma = HMACSHA256.HashData(claveDb, "SICAFIN.Recuperacion.v1"u8);
        try
        {
            var ruta = Path.GetFullPath(target);
            if (OperatingSystem.IsWindows()) ruta = ruta.ToUpperInvariant();
            return HMACSHA256.HashData(claveFirma, JsonSerializer.SerializeToUtf8Bytes(new { Destino = ruta, Solicitud = solicitud }));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(claveDb);
            CryptographicOperations.ZeroMemory(claveFirma);
        }
    }

    private static void ComprobarSolicitud(SqliteConnection db, Solicitud solicitud, SqliteTransaction? transaccion = null)
    {
        var edad = DateTime.UtcNow - solicitud.Fecha;
        if (edad < TimeSpan.Zero || edad > VigenciaRecuperacion)
            throw new InvalidOperationException("La autorización de la recuperación caducó. Prepárela de nuevo.");

        using var command = db.CreateCommand();
        command.Transaction = transaccion;
        command.CommandText = """
            SELECT EXISTS (
                SELECT 1 FROM Usuarios AS u JOIN Roles AS r ON r.Id = u.RolId
                WHERE u.Id = $id AND u.Codigo = $codigo AND u.RolId = $rol AND u.RevisionSeguridad = $revision
                  AND u.Activo = 1 AND u.Bloqueado = 0 AND r.Activo = 1
                  AND EXISTS (SELECT 1 FROM json_each(r.Permisos) WHERE value = $permiso COLLATE NOCASE)
            );
            """;
        command.Parameters.AddWithValue("$id", solicitud.UsuarioId);
        command.Parameters.AddWithValue("$codigo", solicitud.Usuario);
        command.Parameters.AddWithValue("$rol", solicitud.RolId);
        command.Parameters.AddWithValue("$revision", solicitud.Revision);
        command.Parameters.AddWithValue("$permiso", Permisos.AdminUsuarios);
        if (command.ExecuteScalar() is not 1L)
            throw new InvalidOperationException("La cuenta que autorizó la recuperación perdió acceso. Prepárela de nuevo.");
        ComprobarTurnosCerrados(db, "Cierre los turnos de caja abiertos antes de recuperar la base.", transaccion);
    }

    private static void ComprobarTurnosCerrados(SqliteConnection db, string mensaje, SqliteTransaction? transaccion = null)
    {
        using var command = db.CreateCommand();
        command.Transaction = transaccion;
        command.CommandText = "SELECT EXISTS (SELECT 1 FROM TurnosCaja WHERE Estado = 'Abierto');";
        if (command.ExecuteScalar() is 1L)
            throw new InvalidOperationException(mensaje);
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
        // Los índices de búsqueda se derivan del padrón. El arranque los crea si la copia
        // es anterior a su migración y conserva la misma estructura de datos.
        command.CommandText = """
            SELECT type || ':' || name, coalesce(sql,'')
            FROM sqlite_master
            WHERE name NOT LIKE 'sqlite_%'
              AND NOT (type = 'index' AND tbl_name = 'Clientes'
                       AND name IN ('IX_Clientes_Apellidos_Nombres_Id', 'IX_Clientes_FechaIngreso_Estado'))
              AND NOT (type = 'table' AND name IN (
                       'ClientesBusquedaClaves', 'ClientesBusqueda', 'ClientesBusqueda_data',
                       'ClientesBusqueda_idx', 'ClientesBusqueda_config'))
              AND NOT (type = 'trigger' AND tbl_name = 'Clientes'
                       AND name IN ('ClientesBusquedaInsertar', 'ClientesBusquedaActualizar', 'ClientesBusquedaEliminar'))
            ORDER BY type,name;
            """;
        using var reader = command.ExecuteReader(); var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
        while (reader.Read()) result.Add(reader.GetString(0), reader.GetString(1));
        if (!result.ContainsKey("table:Usuarios") || !result.ContainsKey("table:Clientes"))
            throw new InvalidOperationException("El archivo no corresponde a una base de SICAFIN.");
        return result;
    }
    private async Task PrepararCopiaCompatibleAsync(string copia, CancellationToken ct)
    {
        var anterior = Estructura(connectionString, copia);
        var actual = Estructura(connectionString, BaseActual);
        if (anterior.SequenceEqual(actual)) return;

        const string recibos = "table:RecibosCajaRemota";
        if (anterior.ContainsKey(recibos) || !actual.Remove(recibos) || !anterior.SequenceEqual(actual))
            throw RespaldoIncompatible();

        // Solo se actualiza la copia temporal antes de firmarla. Los recibos que ya
        // estén en un respaldo actual se conservan como parte de esa misma copia.
        using (var conexion = Abrir(connectionString, copia, SqliteOpenMode.ReadWrite))
        await using (var db = new SicafinDbContext(new DbContextOptionsBuilder<SicafinDbContext>()
            .UseSqlite(conexion).Options))
        {
            var conocidas = db.Database.GetMigrations().ToArray();
            var aplicadas = (await db.Database.GetAppliedMigrationsAsync(ct)).ToArray();
            if (!aplicadas.SequenceEqual(conocidas.Take(aplicadas.Length)) ||
                conocidas[aplicadas.Length..] is not ([MigracionRecibos] or [MigracionBusqueda, MigracionRecibos]))
                throw RespaldoIncompatible();

            await db.Database.MigrateAsync(MigracionRecibos, ct);
        }
        ComprobarCompatibilidad(connectionString, copia, BaseActual);
    }

    private static void ComprobarCompatibilidad(string template, string source, string target)
    {
        if (!Estructura(template, source).SequenceEqual(Estructura(template, target)))
            throw RespaldoIncompatible();
    }

    private static InvalidOperationException RespaldoIncompatible() =>
        new("El respaldo pertenece a una estructura diferente. Use un respaldo de esta versión de SICAFIN.");
    private static string Hash(string file) { using var stream = File.OpenRead(file); return Convert.ToHexString(SHA256.HashData(stream)); }
}
