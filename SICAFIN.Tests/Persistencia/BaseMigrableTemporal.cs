using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Persistencia;

/// <summary>
/// Base SQLite en un directorio temporal para probar migraciones sobre datos ya existentes: se migra hasta un esquema
/// anterior, se insertan filas con SQL del esquema de entonces y se aplica el resto de migraciones.
/// </summary>
internal static class BaseMigrableTemporal
{
    public static async Task EjecutarAsync(Func<DbContextOptions<SicafinDbContext>, Task> prueba)
    {
        var directorio = Path.Combine(Path.GetTempPath(), "sicafin-mig-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directorio);
        try
        {
            var options = new DbContextOptionsBuilder<SicafinDbContext>()
                .UseSqlite($"Data Source={Path.Combine(directorio, "mig.db")}")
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
