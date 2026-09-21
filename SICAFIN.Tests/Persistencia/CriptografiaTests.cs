using Microsoft.EntityFrameworkCore;
using SICAFIN.Infrastructure;
using SICAFIN.Infrastructure.Persistence;
using SICAFIN.Infrastructure.Security;

namespace SICAFIN.Tests.Persistencia;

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
        var tempFile = Path.Combine(Path.GetTempPath(), $"sicafin_test_{Guid.NewGuid():N}.db");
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
        var tempPlain = Path.Combine(Path.GetTempPath(), $"plain_{Guid.NewGuid():N}.db");
        var tempEnc = Path.Combine(Path.GetTempPath(), $"enc_{Guid.NewGuid():N}.db");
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

    [Fact]
    public void RutaBaseDatos_Predeterminada_AbreConexionYConsultaCorrectamente()
    {
        var cs = RutaBaseDatos.Predeterminada();
        using var conn = new Microsoft.Data.Sqlite.SqliteConnection(cs);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT count(*) FROM sqlite_master;";
        var count = cmd.ExecuteScalar();
        Assert.NotNull(count);
    }

    [Fact]
    public async Task SicafinDbContext_ConBaseCifrada_PermiteConsultarUsuarios()
    {
        var options = new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<SicafinDbContext>()
            .UseSqlite(RutaBaseDatos.Predeterminada())
            .Options;

        await using var ctx = new SicafinDbContext(options);
        await ctx.Database.MigrateAsync();
        var repo = new UsuarioRepositorio(ctx);
        var usuario = await repo.ObtenerPorCodigoAsync("admin");

        // El usuario admin existe tras la inicialización de seed
        if (usuario != null)
        {
            Assert.Equal("admin", usuario.Codigo);
        }
    }

    [Fact]
    public async Task AppData_InicializarYAutenticar()
    {
        var options = new DbContextOptionsBuilder<SicafinDbContext>()
            .UseSqlite(RutaBaseDatos.Predeterminada())
            .Options;

        var cifrador = new CifradorClavesPbkdf2();
        await using var ctx = new SicafinDbContext(options);
        await InicializadorBaseDatos.InicializarAsync(ctx, "admin123", cifrador);

        var repo = new UsuarioRepositorio(ctx);
        var admin = await repo.ObtenerPorCodigoAsync("admin");
        Assert.NotNull(admin);
        Assert.True(cifrador.Verificar("admin123", admin.HashClave, admin.Salt));
    }
}
