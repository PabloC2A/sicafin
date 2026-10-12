using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SICAFIN.Infrastructure.Persistence;

using SICAFIN.Tests.Soporte;

namespace SICAFIN.Tests.Persistencia;

/// <summary>
/// Base SQLite en un directorio temporal para probar migraciones sobre datos ya existentes: se migra hasta un esquema
/// anterior, se insertan filas con SQL del esquema de entonces y se aplica el resto de migraciones.
/// </summary>
internal static class BaseMigrableTemporal
{
    /// <param name="prueba">La prueba, con las opciones de una base nueva en un directorio temporal.</param>
    /// <param name="clave">Si se indica, la base se crea cifrada con SQLCipher con esa clave.</param>
    public static async Task EjecutarAsync(Func<DbContextOptions<SicafinDbContext>, Task> prueba, string? clave = null)
    {
        var directorio = Path.Combine(CarpetasPrueba.Raiz, "sicafin-mig-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directorio);
        try
        {
            var cadena = new SqliteConnectionStringBuilder { DataSource = Path.Combine(directorio, "mig.db") };
            if (clave is not null)
                cadena.Password = clave;

            var options = new DbContextOptionsBuilder<SicafinDbContext>()
                .UseSqlite(cadena.ConnectionString)
                .Options;
            await prueba(options);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(directorio))
                Directory.Delete(directorio, recursive: true);
        }
    }

    public static async Task<List<string>> ColumnasAsync(SicafinDbContext contexto, string tabla)
    {
        await contexto.Database.OpenConnectionAsync();
        try
        {
            using var comando = contexto.Database.GetDbConnection().CreateCommand();
            comando.CommandText = $"PRAGMA table_info({tabla})";
            using var lector = await comando.ExecuteReaderAsync();
            var columnas = new List<string>();
            while (await lector.ReadAsync())
                columnas.Add(lector.GetString(1));
            return columnas;
        }
        finally
        {
            await contexto.Database.CloseConnectionAsync();
        }
    }
}
