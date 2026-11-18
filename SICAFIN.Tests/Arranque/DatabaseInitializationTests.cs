using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Infrastructure.Persistence;
using Xunit;

using SICAFIN.Tests.Soporte;

namespace SICAFIN.Tests.Arranque;

[Collection("BootstrapLifecycle")]
public sealed class DatabaseInitializationTests
{
    [Fact]
    public void T1_Migraciones_BaseDatosNueva_CreaEsquemaYTablasCompletas()
    {
        string dirTemp = CrearDirTemporal();
        string dirLogs = Path.Combine(dirTemp, "logs");
        string dbPath = Path.Combine(dirTemp, "sicafin-f6-t1.db");

        try
        {
            using var bootstrap = Bootstrapper.Iniciar(["--environment", "Development"], dirLogs, rutaDbOverride: dbPath);

            Assert.NotNull(bootstrap);
            Assert.True(bootstrap.DatabaseReady);
            Assert.True(File.Exists(dbPath));
            Assert.True(new FileInfo(dbPath).Length > 0);

            using var scope = bootstrap.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();

            // 1. Todas las migraciones del ensamblado deben estar aplicadas
            var migracionesDefinidas = context.Database.GetMigrations().ToList();
            var migracionesAplicadas = context.Database.GetAppliedMigrations().ToList();
            Assert.NotEmpty(migracionesDefinidas);
            Assert.Equal(migracionesDefinidas, migracionesAplicadas);

            // La nueva migración también debe aplicarse; no fijar un recuento que caduca.
            Assert.Contains("20261004025656_OrdenTransaccionesCredito", migracionesAplicadas);

            // 2. Verificación de presencia del esquema estructural mínimo
            var conn = context.Database.GetDbConnection();
            conn.Open();
            var tablasEsperadas = new[]
            {
                "Clientes",
                "Usuarios",
                "Roles",
                "Sucursales",
                "CuentasContables",
                "AsientosContables",
                "__EFMigrationsHistory"
            };

            foreach (var tabla in tablasEsperadas)
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = @nombreTabla;";
                var p = cmd.CreateParameter();
                p.ParameterName = "@nombreTabla";
                p.Value = tabla;
                cmd.Parameters.Add(p);

                long count = Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                Assert.True(count > 0, $"La tabla '{tabla}' no fue encontrada en sqlite_master.");
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            EliminarDirTemporal(dirTemp);
        }
    }

    [Fact]
    public void T2_ConfiguracionPragmas_WalYForeignKeys_AplicaParametrosCorrectos()
    {
        string dirTemp = CrearDirTemporal();
        string dirLogs = Path.Combine(dirTemp, "logs");
        string dbPath = Path.Combine(dirTemp, "sicafin-f6-t2.db");

        try
        {
            using (var bootstrap = Bootstrapper.Iniciar(["--environment", "Development"], dirLogs, rutaDbOverride: dbPath))
            {
                Assert.True(bootstrap.DatabaseReady);
            }

            SqliteConnection.ClearAllPools();

            // Abrir una nueva conexión SQLite independiente con la clave de Development y ForeignKeys=true
            var builder = new SqliteConnectionStringBuilder
            {
                DataSource = dbPath,
                Password = Environment.GetEnvironmentVariable("SICAFIN_DB_KEY") ?? SICAFIN.Infrastructure.RutaBaseDatos.ClaveRespaldoDesarrollo,
                Mode = SqliteOpenMode.ReadWrite,
                ForeignKeys = true
            };

            using var conn = new SqliteConnection(builder.ConnectionString);
            conn.Open();

            // 1. journal_mode = wal (persistente en archivo)
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "PRAGMA journal_mode;";
                var modo = cmd.ExecuteScalar()?.ToString();
                Assert.Equal("wal", modo, ignoreCase: true);
            }

            // 2. foreign_keys = 1 (garantizado por ForeignKeys = true en el connection string)
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "PRAGMA foreign_keys;";
                var fk = Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                Assert.Equal(1, fk);
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            EliminarDirTemporal(dirTemp);
        }
    }

    [Fact]
    public void T3_FalloDescifrado_ClaveErroneaSobreBaseExistente_LanzaFatalBootstrapException()
    {
        string dirTemp = CrearDirTemporal();
        string dirLogs = Path.Combine(dirTemp, "logs");
        string dbPath = Path.Combine(dirTemp, "sicafin-f6-t3.db");
        const string keyCorrecta = "CLAVE-CORRECTA-2026";
        const string keyErronea = "CLAVE-ERRONEA-9999";

        try
        {
            // Corrida 1: Crear e inicializar con clave correcta
            using (var firstRun = Bootstrapper.Iniciar(["--environment", "Development"], dirLogs, rutaDbOverride: dbPath, claveDbOverride: keyCorrecta))
            {
                Assert.True(firstRun.DatabaseReady);
            }

            SqliteConnection.ClearAllPools();

            // Corrida 2: Intento con clave incorrecta
            var ex = Assert.Throws<FatalBootstrapException>(() =>
                Bootstrapper.Iniciar(["--environment", "Development"], dirLogs, rutaDbOverride: dbPath, claveDbOverride: keyErronea));

            Assert.Equal(1, ex.ExitCode);
            Assert.NotNull(ex.InnerException);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            EliminarDirTemporal(dirTemp);
        }
    }

    [Fact]
    public void T4_NoModificacionDestructiva_AnteClaveIncorrecta_VerificacionSha256()
    {
        string dirTemp = CrearDirTemporal();
        string dirLogs = Path.Combine(dirTemp, "logs");
        string dbPath = Path.Combine(dirTemp, "sicafin-f6-t4.db");
        const string keyCorrecta = "CLAVE-CORRECTA-2026";
        const string keyErronea = "CLAVE-ERRONEA-9999";

        try
        {
            // 1. Inicializar con clave correcta
            using (var firstRun = Bootstrapper.Iniciar(["--environment", "Development"], dirLogs, rutaDbOverride: dbPath, claveDbOverride: keyCorrecta))
            {
                Assert.True(firstRun.DatabaseReady);
            }

            SqliteConnection.ClearAllPools();

            // 2. Capturar hash SHA-256 del archivo existente
            byte[] hashAntes = SHA256.HashData(File.ReadAllBytes(dbPath));
            Assert.NotEmpty(hashAntes);

            // 3. Intento fallido con clave incorrecta
            var ex = Assert.Throws<FatalBootstrapException>(() =>
                Bootstrapper.Iniciar(["--environment", "Development"], dirLogs, rutaDbOverride: dbPath, claveDbOverride: keyErronea));

            Assert.Equal(1, ex.ExitCode);
            SqliteConnection.ClearAllPools();

            // 4. Verificación de no modificación destructiva: archivo byte-for-byte idéntico
            Assert.True(File.Exists(dbPath));
            byte[] hashDespues = SHA256.HashData(File.ReadAllBytes(dbPath));
            Assert.Equal(hashAntes, hashDespues);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            EliminarDirTemporal(dirTemp);
        }
    }

    [Fact]
    public void T5_ConfiguracionPragmas_SobreArchivoSqliteTemporalReal()
    {
        // Inicialización obligatoria de baterías de SQLite
        SQLitePCL.Batteries_V2.Init();

        string dirTemp = CrearDirTemporal();
        string dbPath = Path.Combine(dirTemp, "sicafin-f6-t5-raw.db");

        try
        {
            // Crear conexión sobre archivo SQLite temporal real en disco (nunca :memory:, sin SQLCipher/password)
            var builder = new SqliteConnectionStringBuilder
            {
                DataSource = dbPath,
                Mode = SqliteOpenMode.ReadWriteCreate
            };

            using var connection = new SqliteConnection(builder.ConnectionString);
            connection.Open();

            // Invocar el test seam de configuración de conexión
            DatabaseReadinessInitializer.ConfigureConnection(connection);

            // 1. journal_mode = wal
            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = "PRAGMA journal_mode;";
                var journal = cmd.ExecuteScalar()?.ToString();
                Assert.Equal("wal", journal, ignoreCase: true);
            }

            // 2. synchronous = 1 (en SQLite el valor numérico 1 corresponde al modo NORMAL)
            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = "PRAGMA synchronous;";
                var sync = Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                Assert.Equal(1, sync);
            }

            // 3. foreign_keys = 1 (ON)
            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = "PRAGMA foreign_keys;";
                var fk = Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                Assert.Equal(1, fk);
            }

            // 4. busy_timeout = 5000
            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = "PRAGMA busy_timeout;";
                var timeout = Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                Assert.Equal(5000, timeout);
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            EliminarDirTemporal(dirTemp);
        }
    }

    [Fact]
    public void T6_InvarianteReadiness_CanConnectSinMigracionesPendientesYEsquemaMinimo()
    {
        string dirTemp = CrearDirTemporal();
        string dirLogs = Path.Combine(dirTemp, "logs");
        string dbPath = Path.Combine(dirTemp, "sicafin-f6-t6.db");

        try
        {
            using var bootstrap = Bootstrapper.Iniciar(["--environment", "Development"], dirLogs, rutaDbOverride: dbPath);

            Assert.True(bootstrap.DatabaseReady);
            Assert.False(bootstrap.Disposed);

            using var scope = bootstrap.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();

            // 1. Conectividad verificada
            Assert.True(context.Database.CanConnect());

            // 2. Cero migraciones pendientes
            Assert.False(context.Database.GetPendingMigrations().Any());

            // Invariante 3: Esquema mínimo verificable
            var conn = context.Database.GetDbConnection();
            conn.Open();
            var tablas = new[]
            {
                "Clientes",
                "Usuarios",
                "Roles",
                "Sucursales",
                "CuentasContables",
                "AsientosContables",
                "__EFMigrationsHistory"
            };

            foreach (var t in tablas)
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = @nombreTabla;";
                var p = cmd.CreateParameter();
                p.ParameterName = "@nombreTabla";
                p.Value = t;
                cmd.Parameters.Add(p);

                long existe = Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                Assert.True(existe > 0, $"La tabla estructural '{t}' debe existir.");
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            EliminarDirTemporal(dirTemp);
        }
    }

    [Fact]
    public void T7_FronteraFase6VsFase7_IdentidadCreadaPeroSinDatosDeNegocio()
    {
        string dirTemp = CrearDirTemporal();
        string dirLogs = Path.Combine(dirTemp, "logs");
        string dbPath = Path.Combine(dirTemp, "sicafin-f6-t7.db");

        try
        {
            using var bootstrap = Bootstrapper.Iniciar(["--environment", "Development"], dirLogs, rutaDbOverride: dbPath);

            Assert.True(bootstrap.DatabaseReady);
            Assert.True(bootstrap.IdentityReady);

            using var scope = bootstrap.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();

            // Verifica identidad base (F7) + semillas operativas (F6, PRE-F8)
            Assert.Equal(1, context.Usuarios.Count());
            Assert.Equal(4, context.Roles.Count());
            Assert.Equal(1, context.Sucursales.Count());

            // F6 siembra catálogos y período; el plan contable arranca vacío (lo configura el contador)
            Assert.Equal(4, context.Configuraciones.Count());
            Assert.Equal(1, context.Monedas.Count());
            Assert.Equal(0, context.CuentasContables.Count());
            Assert.Equal(0, context.MapeosRolProducto.Count());
            Assert.Equal(0, context.MapeosRolCredito.Count());
            Assert.Equal(0, context.MapeosRolAporte.Count());
            Assert.Equal(0, context.MapeosActividadFinanciera.Count());
            Assert.True(context.PeriodosContables.Any());
            Assert.Equal(0, context.Clientes.Count());
            Assert.Equal(0, context.AsientosContables.Count());
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            EliminarDirTemporal(dirTemp);
        }
    }

    [Fact]
    public void T8_IdempotenciaCompleta_EjecucionesConsecutivas_ConjuntoMigracionesIdentico()
    {
        string dirTemp = CrearDirTemporal();
        string dirLogs = Path.Combine(dirTemp, "logs");
        string dbPath = Path.Combine(dirTemp, "sicafin-f6-t8.db");

        try
        {
            List<string> migrationIdsRun1;

            // Corrida 1
            using (var b1 = Bootstrapper.Iniciar(["--environment", "Development"], dirLogs, rutaDbOverride: dbPath))
            {
                Assert.True(b1.DatabaseReady);

                using var scope1 = b1.Services.CreateScope();
                var context1 = scope1.ServiceProvider.GetRequiredService<SicafinDbContext>();
                migrationIdsRun1 = context1.Database.GetAppliedMigrations().OrderBy(m => m).ToList();
                Assert.NotEmpty(migrationIdsRun1);
            }

            SqliteConnection.ClearAllPools();

            // Corrida 2
            using (var b2 = Bootstrapper.Iniciar(["--environment", "Development"], dirLogs, rutaDbOverride: dbPath))
            {
                Assert.True(b2.DatabaseReady);

                using var scope2 = b2.Services.CreateScope();
                var context2 = scope2.ServiceProvider.GetRequiredService<SicafinDbContext>();

                var migrationIdsRun2 = context2.Database.GetAppliedMigrations().OrderBy(m => m).ToList();

                // Aserciones verificables de idempotencia
                Assert.Equal(migrationIdsRun1, migrationIdsRun2);
                Assert.Equal(migrationIdsRun1.Count, migrationIdsRun2.Count);
                Assert.False(context2.Database.GetPendingMigrations().Any());
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            EliminarDirTemporal(dirTemp);
        }
    }

    private static string CrearDirTemporal()
    {
        string path = Path.Combine(CarpetasPrueba.Raiz, "SICAFIN_F6_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static void EliminarDirTemporal(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, true);
            }
        }
        catch
        {
        }
    }
}
