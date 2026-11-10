using Microsoft.EntityFrameworkCore;
using SICAFIN.Infrastructure;
using SICAFIN.Infrastructure.Persistence;
using SICAFIN.Infrastructure.Security;

using SICAFIN.Tests.Soporte;

namespace SICAFIN.Tests.Persistencia;

// Lee SICAFIN_ENVIRONMENT y SICAFIN_DB_KEY (RutaBaseDatos): en la misma colección que las pruebas que las modifican.
[Collection("BootstrapLifecycle")]
public sealed class CriptografiaTests
{
    private readonly CifradorClavesPbkdf2 _cifrador = new();

    [Fact]
    public void CrearHash_GeneraHashYSaltNoVaciosYDiferentes()
    {
        var (hash1, salt1) = _cifrador.CrearHash("password123");
        var (hash2, salt2) = _cifrador.CrearHash("password123");

        Assert.False(string.IsNullOrWhiteSpace(hash1));
        Assert.False(string.IsNullOrWhiteSpace(salt1));
        Assert.NotEqual(salt1, salt2); // Cada hash debe tener su propio salt aleatorio
        Assert.NotEqual(hash1, hash2);
    }

    [Fact]
    public void Verificar_ConClaveCorrecta_RetornaTrue()
    {
        const string clave = "Admin.2026!#Segura";
        var (hash, salt) = _cifrador.CrearHash(clave);

        var resultado = _cifrador.Verificar(clave, hash, salt);

        Assert.True(resultado);
    }

    [Fact]
    public void Verificar_ConClaveIncorrecta_RetornaFalse()
    {
        var (hash, salt) = _cifrador.CrearHash("ClaveOriginal");

        var resultado = _cifrador.Verificar("ClaveIncorrecta", hash, salt);

        Assert.False(resultado);
    }

    [Fact]
    public void Verificar_ConBase64Invalido_RetornaFalseSinExcepcion()
    {
        var resultado1 = _cifrador.Verificar("clave", "no-es-base64", "no-es-base64");
        var resultado2 = _cifrador.Verificar("clave", "", "");

        Assert.False(resultado1);
        Assert.False(resultado2);
    }

    [Fact]
    public void RutaBaseDatos_Predeterminada_ConstruyeCadenaConPassword()
    {
        var cadena = RutaBaseDatos.Predeterminada();

        Assert.Contains("Data Source=", cadena);
        Assert.Contains("Password=", cadena);
    }

    [Fact]
    public void RutaBaseDatos_ClaveCifrado_RetornaClaveValidaEnDesarrollo()
    {
        var clave = RutaBaseDatos.ClaveCifrado();

        Assert.True(clave.Length >= 8);
    }

    [Fact]
    public void Sqlite_ConCifradoSqlCipher_AbreConexionYOperaCorrectamente()
    {
        var tempFile = Path.Combine(CarpetasPrueba.Raiz, $"sicafin_test_{Guid.NewGuid():N}.db");
        try
        {
            var builder = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder
            {
                DataSource = tempFile,
                Password = "ClavePruebaSQLCipher2026!"
            };

            using (var conexion = new Microsoft.Data.Sqlite.SqliteConnection(builder.ConnectionString))
            {
                conexion.Open();
                using var cmd = conexion.CreateCommand();
                cmd.CommandText = "CREATE TABLE Prueba (Id INT, Nombre TEXT); INSERT INTO Prueba VALUES (1, 'Test');";
                cmd.ExecuteNonQuery();
            }

            // Verificar lectura con la clave correcta
            using (var conexion = new Microsoft.Data.Sqlite.SqliteConnection(builder.ConnectionString))
            {
                conexion.Open();
                using var cmd = conexion.CreateCommand();
                cmd.CommandText = "SELECT Nombre FROM Prueba WHERE Id = 1;";
                var valor = cmd.ExecuteScalar()?.ToString();
                Assert.Equal("Test", valor);
            }
        }
        finally
        {
            if (File.Exists(tempFile))
            {
                try { File.Delete(tempFile); } catch { }
            }
        }
    }

    [Fact]
    public void MigrarBaseDatosSinCifrar_A_Cifrada_ConservaDatosYPermiteAccesoConClave()
    {
        var tempPlain = Path.Combine(CarpetasPrueba.Raiz, $"plain_{Guid.NewGuid():N}.db");
        var tempEnc = Path.Combine(CarpetasPrueba.Raiz, $"enc_{Guid.NewGuid():N}.db");
        const string clave = "ClavePruebaSQLCipher2026!";

        try
        {
            // 1. Crear base de datos sin cifrar (plana)
            var plainBuilder = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder { DataSource = tempPlain };
            using (var plainConn = new Microsoft.Data.Sqlite.SqliteConnection(plainBuilder.ConnectionString))
            {
                plainConn.Open();
                using var cmd = plainConn.CreateCommand();
                cmd.CommandText = "CREATE TABLE Usuarios (Id INT, Nombre TEXT); INSERT INTO Usuarios VALUES (1, 'Admin');";
                cmd.ExecuteNonQuery();
            }

            // 2. Exportar a cifrada con SQLCipher usando sqlcipher_export
            using (var plainConn = new Microsoft.Data.Sqlite.SqliteConnection(plainBuilder.ConnectionString))
            {
                plainConn.Open();
                using var cmd = plainConn.CreateCommand();
                cmd.CommandText = $"ATTACH DATABASE '{tempEnc.Replace("'", "''")}' AS encrypted KEY '{clave.Replace("'", "''")}';";
                cmd.ExecuteNonQuery();
                cmd.CommandText = "SELECT sqlcipher_export('encrypted');";
                cmd.ExecuteNonQuery();
                cmd.CommandText = "DETACH DATABASE encrypted;";
                cmd.ExecuteNonQuery();
            }

            // 3. Verificar que la base cifrada se abre correctamente con la clave
            var encBuilder = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder
            {
                DataSource = tempEnc,
                Password = clave
            };
            using (var encConn = new Microsoft.Data.Sqlite.SqliteConnection(encBuilder.ConnectionString))
            {
                encConn.Open();
                using var cmd = encConn.CreateCommand();
                cmd.CommandText = "SELECT Nombre FROM Usuarios WHERE Id = 1;";
                var nombre = cmd.ExecuteScalar()?.ToString();
                Assert.Equal("Admin", nombre);
            }

            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();

            // 4. Verificar que la base cifrada YA NO tiene el encabezado 'SQLite format 3'
            var header = new byte[16];
            using (var fs = File.OpenRead(tempEnc))
            {
                fs.ReadExactly(header, 0, 16);
            }
            Assert.NotEqual("SQLite format 3\0"u8.ToArray(), header);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(tempPlain)) try { File.Delete(tempPlain); } catch { }
            if (File.Exists(tempEnc)) try { File.Delete(tempEnc); } catch { }
        }
    }

    // Las tres pruebas que siguen usaban RutaBaseDatos.Predeterminada(): la base real de %AppData%\Sicafin del
    // desarrollador (migrarla, sembrar admin/admin123 y, si era SQLite sin cifrar, borrarla). Ahora cada una crea su
    // propia base cifrada en el directorio temporal y la elimina al terminar.

    private const string ClaveDePrueba = RutaBaseDatos.ClaveRespaldoDesarrollo;

    [Fact]
    public void BaseCifradaNueva_AbreConexionYConsultaCorrectamente()
    {
        var archivo = Path.Combine(CarpetasPrueba.Raiz, $"sicafin_cripto_{Guid.NewGuid():N}.db");
        try
        {
            var cadena = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder
            {
                DataSource = archivo,
                Password = ClaveDePrueba
            };

            using (var conn = new Microsoft.Data.Sqlite.SqliteConnection(cadena.ConnectionString))
            {
                conn.Open();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "CREATE TABLE Prueba (Id INT);";
                cmd.ExecuteNonQuery();
                cmd.CommandText = "SELECT count(*) FROM sqlite_master;";
                Assert.Equal(1L, cmd.ExecuteScalar());
            }

            // Con otra clave el archivo no se abre: es de verdad una base cifrada.
            cadena.Password = "otra-clave-2026";
            using var incorrecta = new Microsoft.Data.Sqlite.SqliteConnection(cadena.ConnectionString);
            Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(() =>
            {
                incorrecta.Open();
                using var consulta = incorrecta.CreateCommand();
                consulta.CommandText = "SELECT count(*) FROM sqlite_master;";
                consulta.ExecuteScalar();
            });
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(archivo))
                try { File.Delete(archivo); } catch { /* el directorio temporal se limpia solo */ }
        }
    }

    [Fact]
    public async Task SicafinDbContext_ConBaseCifradaMigrada_ConsultaUsuariosYEstaVacia()
    {
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            await using var ctx = new SicafinDbContext(options);
            await ctx.Database.MigrateAsync();

            var admin = await new UsuarioRepositorio(ctx).ObtenerPorCodigoAsync("admin");

            // Migrar crea el esquema, no siembra: el admin aparece al inicializar (prueba siguiente).
            Assert.Null(admin);
            Assert.Empty(await ctx.Usuarios.ToListAsync());
        }, ClaveDePrueba);
    }

    [Fact]
    public async Task Inicializar_EnUnaBaseCifradaNueva_CreaElAdminYAutentica()
    {
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            var cifrador = new CifradorClavesPbkdf2();
            await using var ctx = new SicafinDbContext(options);
            await InicializadorBaseDatos.InicializarAsync(ctx, "admin123", cifrador);

            var admin = await new UsuarioRepositorio(ctx).ObtenerPorCodigoAsync("admin");

            Assert.NotNull(admin);
            Assert.True(cifrador.Verificar("admin123", admin.HashClave, admin.Salt));
            Assert.False(cifrador.Verificar("otra", admin.HashClave, admin.Salt));
        }, ClaveDePrueba);
    }
}
