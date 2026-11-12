using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Common;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Infrastructure;
using SICAFIN.Infrastructure.Persistence;
using SICAFIN.Infrastructure.Seeds;
using Xunit;

using SICAFIN.Tests.Soporte;

namespace SICAFIN.Tests.Arranque;

[Collection("BootstrapLifecycle")]
public sealed class IdentityProvisioningTests
{
    [Fact]
    public void T1_AprovisionamientoInicial_BaseNueva_CreaSucursalRolesYAdmin()
    {
        string dirTemp = CrearDirTemporal();
        string dirLogs = Path.Combine(dirTemp, "logs");
        string dbPath = Path.Combine(dirTemp, "sicafin-f7-t1.db");

        try
        {
            using var bootstrap = Bootstrapper.Iniciar(
                ["--environment", "Development"],
                dirLogs,
                rutaDbOverride: dbPath,
                claveAdminOverride: "AdminSeguro123!");

            Assert.NotNull(bootstrap);
            Assert.True(bootstrap.DatabaseReady);
            Assert.True(bootstrap.IdentityReady);

            using var scope = bootstrap.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();

            // 1. Sucursal Matriz "01" creada y activa
            var sucursales = context.Sucursales.ToList();
            Assert.Single(sucursales);
            var matriz = sucursales[0];
            Assert.Equal(OficinaUnica.CodigoSucursal, matriz.Codigo);
            Assert.Equal("Oficina Matriz", matriz.Nombre);
            Assert.True(matriz.Activa);
            Assert.True(matriz.EsMatriz);

            // 2. Exactamente los 4 roles estructurales creados y activos
            var roles = context.Roles.ToList();
            Assert.Equal(4, roles.Count);
            foreach (var (nombre, _, _) in SeedRoles.Roles)
            {
                var rol = roles.FirstOrDefault(r => r.Nombre == nombre);
                Assert.NotNull(rol);
                Assert.True(rol.Activo);
            }

            // 3. Usuario admin inicial vinculado al rol Administrador
            var usuarios = context.Usuarios.ToList();
            Assert.Single(usuarios);
            var admin = usuarios[0];
            Assert.Equal("admin", admin.Codigo);
            Assert.Equal("Administrador del sistema", admin.Nombres);
            Assert.True(admin.Activo);
            Assert.False(admin.Bloqueado);

            var rolAdmin = roles.First(r => r.Nombre == "Administrador");
            Assert.Equal(rolAdmin.Id, admin.RolId);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            EliminarDirTemporal(dirTemp);
        }
    }

    [Fact]
    public void T2_SeguridadHash_ClaveAdmin_UsaPbkdf2YNuncaTextoPlano()
    {
        string dirTemp = CrearDirTemporal();
        string dirLogs = Path.Combine(dirTemp, "logs");
        string dbPath = Path.Combine(dirTemp, "sicafin-f7-t2.db");
        const string clavePlana = "SuperClaveAdmin2026!";

        try
        {
            using var bootstrap = Bootstrapper.Iniciar(
                ["--environment", "Development"],
                dirLogs,
                rutaDbOverride: dbPath,
                claveAdminOverride: clavePlana);

            Assert.True(bootstrap.IdentityReady);

            using var scope = bootstrap.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            var cifrador = scope.ServiceProvider.GetRequiredService<ICifradorClaves>();

            var admin = context.Usuarios.First(u => u.Codigo == "admin");

            // Nunca debe persistirse la clave en texto plano
            Assert.NotEqual(clavePlana, admin.HashClave);
            Assert.False(string.IsNullOrWhiteSpace(admin.HashClave));
            Assert.False(string.IsNullOrWhiteSpace(admin.Salt));

            // Verificación con ICifradorClaves
            Assert.True(cifrador.Verificar(clavePlana, admin.HashClave, admin.Salt));
            Assert.False(cifrador.Verificar("ClaveEquivocada123!", admin.HashClave, admin.Salt));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            EliminarDirTemporal(dirTemp);
        }
    }

    [Fact]
    public void T3_Idempotencia_SegundoArranqueConClaveDistinta_NoDuplicaNiSobreescribeCredencial()
    {
        string dirTemp = CrearDirTemporal();
        string dirLogs = Path.Combine(dirTemp, "logs");
        string dbPath = Path.Combine(dirTemp, "sicafin-f7-t3.db");
        const string claveArranque1 = "PrimeraClaveAdmin123!";
        const string claveArranque2 = "SegundaClaveDistinta456!";

        string hashInicial;
        string saltInicial;

        try
        {
            // Primer arranque: provisiona identidad inicial
            using (var bootstrap1 = Bootstrapper.Iniciar(
                ["--environment", "Development"],
                dirLogs,
                rutaDbOverride: dbPath,
                claveAdminOverride: claveArranque1))
            {
                Assert.True(bootstrap1.DatabaseReady);
                Assert.True(bootstrap1.IdentityReady);

                using var scope1 = bootstrap1.Services.CreateScope();
                var db1 = scope1.ServiceProvider.GetRequiredService<SicafinDbContext>();
                var admin1 = db1.Usuarios.First(u => u.Codigo == "admin");
                hashInicial = admin1.HashClave;
                saltInicial = admin1.Salt;
            }

            SqliteConnection.ClearAllPools();

            // Segundo arranque sobre la misma base física con clave diferente
            using (var bootstrap2 = Bootstrapper.Iniciar(
                ["--environment", "Development"],
                dirLogs,
                rutaDbOverride: dbPath,
                claveAdminOverride: claveArranque2))
            {
                Assert.True(bootstrap2.DatabaseReady);
                Assert.True(bootstrap2.IdentityReady);

                using var scope2 = bootstrap2.Services.CreateScope();
                var db2 = scope2.ServiceProvider.GetRequiredService<SicafinDbContext>();
                var cifrador = scope2.ServiceProvider.GetRequiredService<ICifradorClaves>();

                // Conteo inalterado: no duplica entidades
                Assert.Equal(1, db2.Sucursales.Count());
                Assert.Equal(4, db2.Roles.Count());
                Assert.Equal(1, db2.Usuarios.Count());

                var admin2 = db2.Usuarios.First(u => u.Codigo == "admin");
                // Hash y salt permanecen exactamente idénticos al primer arranque
                Assert.Equal(hashInicial, admin2.HashClave);
                Assert.Equal(saltInicial, admin2.Salt);

                // La credencial válida sigue siendo la del primer arranque
                Assert.True(cifrador.Verificar(claveArranque1, admin2.HashClave, admin2.Salt));
                Assert.False(cifrador.Verificar(claveArranque2, admin2.HashClave, admin2.Salt));
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            EliminarDirTemporal(dirTemp);
        }
    }

    [Fact]
    public void T4_GestionSecretos_EnProduccion_SinClaveAdmin_FallaFastYSinIdentidadParcial()
    {
        string dirTemp = CrearDirTemporal();
        string dirLogs = Path.Combine(dirTemp, "logs");
        string dbPath = Path.Combine(dirTemp, "sicafin-f7-t4.db");

        var originalAdminKey = Environment.GetEnvironmentVariable("SICAFIN_ADMIN_KEY");
        var originalAdminPassword = Environment.GetEnvironmentVariable("SICAFIN_ADMIN_PASSWORD");

        try
        {
            // Aislamiento riguroso de variables de entorno de administración
            Environment.SetEnvironmentVariable("SICAFIN_ADMIN_KEY", null);
            Environment.SetEnvironmentVariable("SICAFIN_ADMIN_PASSWORD", null);

            var args = new[] { "--environment", "Production" };

            // Proveemos clave de BD válida para que F5 y F6 alcancen DATABASE READY y el fallo sea 100% de F7
            var ex = Assert.Throws<FatalBootstrapException>(() => Bootstrapper.Iniciar(
                args,
                dirLogs,
                rutaDbOverride: dbPath,
                claveDbOverride: "SuperClaveValida123!"));

            Assert.Equal(1, ex.ExitCode);
            Assert.Contains("Falta la clave administrativa inicial", ex.Message, StringComparison.OrdinalIgnoreCase);

            SqliteConnection.ClearAllPools();

            // Inspección con conexión independiente: valida que no se dejó estado parcial
            var builder = new SqliteConnectionStringBuilder
            {
                DataSource = dbPath,
                Password = "SuperClaveValida123!",
                Mode = SqliteOpenMode.ReadWrite,
                ForeignKeys = true
            };

            using var conn = new SqliteConnection(builder.ConnectionString);
            conn.Open();

            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM Sucursales; SELECT COUNT(*) FROM Roles; SELECT COUNT(*) FROM Usuarios;";
            using var reader = cmd.ExecuteReader();

            Assert.True(reader.Read());
            Assert.Equal(0, reader.GetInt64(0));

            Assert.True(reader.NextResult());
            Assert.True(reader.Read());
            Assert.Equal(0, reader.GetInt64(0));

            Assert.True(reader.NextResult());
            Assert.True(reader.Read());
            Assert.Equal(0, reader.GetInt64(0));
        }
        finally
        {
            Environment.SetEnvironmentVariable("SICAFIN_ADMIN_KEY", originalAdminKey);
            Environment.SetEnvironmentVariable("SICAFIN_ADMIN_PASSWORD", originalAdminPassword);
            SqliteConnection.ClearAllPools();
            EliminarDirTemporal(dirTemp);
        }
    }

    [Fact]
    public void T5_GestionSecretos_EnProduccion_ConClaveCorta_LanzaFatalBootstrapException()
    {
        string dirTemp = CrearDirTemporal();
        string dirLogs = Path.Combine(dirTemp, "logs");
        string dbPath = Path.Combine(dirTemp, "sicafin-f7-t5.db");

        var originalAdminKey = Environment.GetEnvironmentVariable("SICAFIN_ADMIN_KEY");
        var originalAdminPassword = Environment.GetEnvironmentVariable("SICAFIN_ADMIN_PASSWORD");

        try
        {
            Environment.SetEnvironmentVariable("SICAFIN_ADMIN_KEY", null);
            Environment.SetEnvironmentVariable("SICAFIN_ADMIN_PASSWORD", null);

            var args = new[] { "--environment", "Production", "--Admin:Password", "1234567" };

            var ex = Assert.Throws<FatalBootstrapException>(() => Bootstrapper.Iniciar(
                args,
                dirLogs,
                rutaDbOverride: dbPath,
                claveDbOverride: "SuperClaveValida123!"));

            Assert.Equal(1, ex.ExitCode);
            Assert.Contains("menos de 8 caracteres", ex.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Environment.SetEnvironmentVariable("SICAFIN_ADMIN_KEY", originalAdminKey);
            Environment.SetEnvironmentVariable("SICAFIN_ADMIN_PASSWORD", originalAdminPassword);
            SqliteConnection.ClearAllPools();
            EliminarDirTemporal(dirTemp);
        }
    }

    [Fact]
    public void T6_GestionSecretos_EnDesarrollo_SinClaveAdmin_AplicaFallbackLocalConAviso()
    {
        string dirTemp = CrearDirTemporal();
        string dirLogs = Path.Combine(dirTemp, "logs");
        string dbPath = Path.Combine(dirTemp, "sicafin-f7-t6.db");

        var originalAdminKey = Environment.GetEnvironmentVariable("SICAFIN_ADMIN_KEY");
        var originalAdminPassword = Environment.GetEnvironmentVariable("SICAFIN_ADMIN_PASSWORD");

        try
        {
            Environment.SetEnvironmentVariable("SICAFIN_ADMIN_KEY", null);
            Environment.SetEnvironmentVariable("SICAFIN_ADMIN_PASSWORD", null);

            string hashAdmin;
            string saltAdmin;

            using (var bootstrap = Bootstrapper.Iniciar(
                ["--environment", "Development"],
                dirLogs,
                rutaDbOverride: dbPath))
            {
                Assert.True(bootstrap.IdentityReady);

                using var scope = bootstrap.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
                var cifrador = scope.ServiceProvider.GetRequiredService<ICifradorClaves>();

                var admin = db.Usuarios.First(u => u.Codigo == "admin");
                hashAdmin = admin.HashClave;
                saltAdmin = admin.Salt;

                // Debe haberse aprovisionado con el secreto local predeterminado "admin123"
                Assert.True(cifrador.Verificar(IdentitySecretResolver.DefaultDevelopmentAdminPassword, hashAdmin, saltAdmin));
            }

            // Dispose determinista del bootstrap para verificar el contenido del log
            string contenidoLog = LeerContenidoLogs(dirLogs);
            Assert.Contains("Primer arranque en entorno Development sin clave administrativa provista", contenidoLog, StringComparison.OrdinalIgnoreCase);

            // Regla de sanitización: jamás escribir la clave plana en el archivo de log
            Assert.DoesNotContain(IdentitySecretResolver.DefaultDevelopmentAdminPassword, contenidoLog, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Environment.SetEnvironmentVariable("SICAFIN_ADMIN_KEY", originalAdminKey);
            Environment.SetEnvironmentVariable("SICAFIN_ADMIN_PASSWORD", originalAdminPassword);
            SqliteConnection.ClearAllPools();
            EliminarDirTemporal(dirTemp);
        }
    }

    [Fact]
    public void T7_FronteraEstricta_Fase7VsContabilidad_CeroCuentasOAsientosInicializados()
    {
        string dirTemp = CrearDirTemporal();
        string dirLogs = Path.Combine(dirTemp, "logs");
        string dbPath = Path.Combine(dirTemp, "sicafin-f7-t7.db");

        try
        {
            using var bootstrap = Bootstrapper.Iniciar(
                ["--environment", "Development"],
                dirLogs,
                rutaDbOverride: dbPath,
                claveAdminOverride: "AdminSeguro123!");

            Assert.True(bootstrap.IdentityReady);

            using var scope = bootstrap.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();

            // Frontera F7: no crea clientes ni asientos. El plan contable arranca vacío (lo configura el contador);
            // los catálogos los siembra F6 como precondición (PRE-F8).
            Assert.Equal(0, context.CuentasContables.Count());
            Assert.Equal(0, context.AsientosContables.Count());
            Assert.Equal(0, context.Clientes.Count());

            // Pero sí existe identidad inicial
            Assert.Equal(1, context.Usuarios.Count());
            Assert.Equal(4, context.Roles.Count());
            Assert.Equal(1, context.Sucursales.Count());
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            EliminarDirTemporal(dirTemp);
        }
    }

    [Fact]
    public void T8_InvarianteDobleReady_DatabaseReadyEIdentityReadyAmbosVerdaderos()
    {
        string dirTemp = CrearDirTemporal();
        string dirLogs = Path.Combine(dirTemp, "logs");
        string dbPath = Path.Combine(dirTemp, "sicafin-f7-t8.db");

        try
        {
            using var bootstrap = Bootstrapper.Iniciar(
                ["--environment", "Development"],
                dirLogs,
                rutaDbOverride: dbPath,
                claveAdminOverride: "AdminSeguro123!");

            Assert.NotNull(bootstrap);
            Assert.True(bootstrap.DatabaseReady);
            Assert.True(bootstrap.IdentityReady);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            EliminarDirTemporal(dirTemp);
        }
    }

    [Fact]
    public void T9_Rollback_FalloDuranteProvisionamiento_NoDejaEstadoParcial()
    {
        string dirTemp = CrearDirTemporal();
        string dirLogs = Path.Combine(dirTemp, "logs");
        string dbPath = Path.Combine(dirTemp, "sicafin-f7-t9.db");

        try
        {
            // 1. Act: Forzamos fallo intra-transaccional antes de commit mediante ICifradorClaves falso en configureServicesOverride
            var ex = Assert.Throws<FatalBootstrapException>(() => Bootstrapper.Iniciar(
                ["--environment", "Development"],
                dirLogs,
                rutaDbOverride: dbPath,
                claveAdminOverride: "AdminSeguro123!",
                configureServicesOverride: services =>
                {
                    // Reemplaza el ICifradorClaves de infraestructura por el stub que lanza excepción en CrearHash
                    services.AddSingleton<ICifradorClaves>(new StubCifradorFalla());
                }));

            Assert.Equal(1, ex.ExitCode);
            Assert.IsType<InvalidOperationException>(ex.InnerException);
            Assert.Equal("Simulación de fallo para rollback", ex.InnerException.Message);

            // 2. Inspección post-rollback con conexión SQLite independiente (al fallar no existe BootstrapResult)
            SqliteConnection.ClearAllPools();

            var builder = new SqliteConnectionStringBuilder
            {
                DataSource = dbPath,
                Password = RutaBaseDatos.ClaveRespaldoDesarrollo,
                Mode = SqliteOpenMode.ReadWrite,
                ForeignKeys = true
            };

            using var conn = new SqliteConnection(builder.ConnectionString);
            conn.Open();

            // a) Cero registros en tablas de identidad (rollback atómico completo de sucursal, roles y admin)
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT COUNT(*) FROM Sucursales; SELECT COUNT(*) FROM Roles; SELECT COUNT(*) FROM Usuarios;";
                using var reader = cmd.ExecuteReader();

                Assert.True(reader.Read());
                Assert.Equal(0, reader.GetInt64(0));

                Assert.True(reader.NextResult());
                Assert.True(reader.Read());
                Assert.Equal(0, reader.GetInt64(0));

                Assert.True(reader.NextResult());
                Assert.True(reader.Read());
                Assert.Equal(0, reader.GetInt64(0));
            }

            // b) Las tablas y el esquema estructural de F6 permanecen intactos
            string[] tablasEsperadas = ["Usuarios", "Roles", "Sucursales", "Clientes", "CuentasContables", "__EFMigrationsHistory"];
            foreach (var tabla in tablasEsperadas)
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = @nombreTabla;";
                var p = cmd.CreateParameter();
                p.ParameterName = "@nombreTabla";
                p.Value = tabla;
                cmd.Parameters.Add(p);

                long existe = Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                Assert.True(existe > 0, $"La tabla '{tabla}' de F6 no existe en la base de datos.");
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            EliminarDirTemporal(dirTemp);
        }
    }

    private sealed class StubCifradorFalla : ICifradorClaves
    {
        public (string Hash, string Salt) CrearHash(string clavePlana)
        {
            throw new InvalidOperationException("Simulación de fallo para rollback");
        }

        public bool Verificar(string clavePlana, string hash, string salt) => false;
    }

    private static string LeerContenidoLogs(string dirLogs)
    {
        string[] archivos = Directory.GetFiles(dirLogs, "sicafin-*.log");
        if (archivos.Length == 0)
        {
            return string.Empty;
        }

        using var fs = new FileStream(archivos[0], FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(fs);
        return reader.ReadToEnd();
    }

    private static string CrearDirTemporal()
    {
        string path = Path.Combine(CarpetasPrueba.Raiz, "SICAFIN_F7_" + Guid.NewGuid().ToString("N"));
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
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
