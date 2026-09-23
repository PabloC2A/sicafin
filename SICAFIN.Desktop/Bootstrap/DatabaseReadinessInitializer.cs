using System;
using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SICAFIN.Infrastructure;
using SICAFIN.Infrastructure.Persistence;
// InicializadorBaseDatos vive en SICAFIN.Infrastructure (mismo using de arriba).

namespace SICAFIN.Desktop.Bootstrap;

internal sealed partial class DatabaseReadinessInitializer
{
    private readonly SicafinDbContext _db;
    private readonly ILogger<DatabaseReadinessInitializer> _logger;

    public DatabaseReadinessInitializer(
        SicafinDbContext db,
        ILogger<DatabaseReadinessInitializer> logger)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public void Initialize()
    {
        var connection = OpenConnection();
        ConfigureConnection(connection);
        Migrate();
        AsegurarSemillasOperativas();
        VerifyReadiness();
    }

    /// <summary>
    /// PRE-F8: F6 garantiza las semillas operativas (catálogos + plan contable +
    /// período) como precondición de negocio. F7 solo aprovisiona identidad.
    /// Idempotente; un fallo detiene el arranque antes de DATABASE READY.
    /// </summary>
    private void AsegurarSemillasOperativas()
    {
        InicializadorBaseDatos
            .AsegurarSemillasOperativasAsync(_db)
            .GetAwaiter()
            .GetResult();
    }

    internal DbConnection OpenConnection()
    {
        var connection = _db.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            connection.Open();
        }
        return connection;
    }

    internal static void ConfigureConnection(DbConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);

        EjecutarPragma(connection, "PRAGMA journal_mode = WAL;");
        EjecutarPragma(connection, "PRAGMA synchronous = NORMAL;");
        EjecutarPragma(connection, "PRAGMA foreign_keys = ON;");
        EjecutarPragma(connection, "PRAGMA busy_timeout = 5000;");
    }

    private static void EjecutarPragma(DbConnection connection, string pragmaSql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = pragmaSql;
        command.ExecuteNonQuery();
    }

    internal void Migrate()
    {
        _db.Database.Migrate();
    }

    internal void VerifyReadiness()
    {
        // 1. Comprobación independiente de conectividad
        if (!_db.Database.CanConnect())
        {
            throw new InvalidOperationException("No se pudo conectar a la base de datos.");
        }

        // 2. Comprobación de que no quedaron migraciones pendientes
        if (_db.Database.GetPendingMigrations().Any())
        {
            throw new InvalidOperationException("Existen migraciones pendientes sin aplicar.");
        }

        // 3. Verificación explícita de presencia con coincidencia exacta (type = 'table' y name = @nombreTabla)
        var connection = _db.Database.GetDbConnection();
        var tablasRequeridas = new[]
        {
            "Clientes",
            "Usuarios",
            "Roles",
            "Sucursales",
            "CuentasContables",
            "AsientosContables",
            "__EFMigrationsHistory"
        };

        foreach (var tabla in tablasRequeridas)
        {
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = @nombreTabla;";
            var parametro = command.CreateParameter();
            parametro.ParameterName = "@nombreTabla";
            parametro.Value = tabla;
            command.Parameters.Add(parametro);

            long existe = Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
            if (existe == 0)
            {
                throw new InvalidOperationException($"La verificación del esquema falló: no se encontró la tabla requerida '{tabla}'.");
            }
        }

        LogDatabaseReady(_logger);
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Persistencia verificada con éxito. Estado: DATABASE READY.")]
    private static partial void LogDatabaseReady(ILogger logger);
}
