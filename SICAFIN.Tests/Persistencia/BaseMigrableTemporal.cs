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

    /// <summary>
    /// Inserta una fila en el esquema de entonces con las columnas indicadas y completa las demás obligatorias sin valor por
    /// defecto con un valor neutro (0 o texto «0»), sin claves foráneas: la prueba solo fija lo que la migración lee.
    /// </summary>
    public static async Task InsertarAsync(SicafinDbContext contexto, string tabla, params (string Columna, object Valor)[] valores)
    {
        await contexto.Database.OpenConnectionAsync();
        try
        {
            var conexion = contexto.Database.GetDbConnection();
            var dados = valores.ToDictionary(v => v.Columna, v => v.Valor, StringComparer.OrdinalIgnoreCase);

            using (var info = conexion.CreateCommand())
            {
                info.CommandText = $"PRAGMA table_info({tabla})";
                using var lector = await info.ExecuteReaderAsync();
                while (await lector.ReadAsync())
                {
                    var (columna, tipo, obligatoria, conDefecto) =
                        (lector.GetString(1), lector.GetString(2), lector.GetInt32(3) == 1, !lector.IsDBNull(4));
                    if (obligatoria && !conDefecto && !dados.ContainsKey(columna))
                        dados[columna] = tipo.Contains("INT", StringComparison.OrdinalIgnoreCase) ? 0 : "0";
                }
            }

            using (var sinClaves = conexion.CreateCommand())
            {
                sinClaves.CommandText = "PRAGMA foreign_keys = OFF";
                await sinClaves.ExecuteNonQueryAsync();
            }

            using var insertar = conexion.CreateCommand();
            var columnas = dados.Keys.ToList();
            insertar.CommandText = $"INSERT INTO {tabla} ({string.Join(", ", columnas)}) " +
                                   $"VALUES ({string.Join(", ", columnas.Select((_, i) => $"$p{i}"))})";
            for (var i = 0; i < columnas.Count; i++)
            {
                var parametro = insertar.CreateParameter();
                parametro.ParameterName = $"$p{i}";
                parametro.Value = dados[columnas[i]] is Guid id ? id.ToString().ToUpperInvariant() : dados[columnas[i]];
                insertar.Parameters.Add(parametro);
            }
            await insertar.ExecuteNonQueryAsync();
        }
        finally
        {
            await contexto.Database.CloseConnectionAsync();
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
