using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Common;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Infrastructure.Persistence;
using System.Text.Json;

namespace SICAFIN.Tests.Desktop;

/// <summary>Recursos por caso: xUnit libera incluso cuando falla el login o una aserción.</summary>
public abstract class E2EJourneyTest : IDisposable
{
    private readonly List<(BootstrapResult Boot, string Directory, string Connection)> resources = [];

    protected BootstrapResult Own(BootstrapResult boot, string directory)
    {
        using var scope = boot.Services.CreateScope();
        var connection = scope.ServiceProvider.GetRequiredService<SicafinDbContext>().Database.GetConnectionString()!;
        resources.Add((boot, directory, connection));
        AsegurarPeriodoDeLaFechaOperativa(scope.ServiceProvider);
        return boot;
    }

    /// <summary>
    /// El arranque asegura el período del mes REAL del reloj, pero cada jornada fija su propia fecha operativa. Con la
    /// contabilización estricta (sin período no hay asiento), una jornada con fecha de otro mes fallaría apenas el
    /// reloj cambiara de mes: se asegura el período de la fecha operativa de la jornada.
    /// </summary>
    private static void AsegurarPeriodoDeLaFechaOperativa(IServiceProvider servicios)
    {
        var hoy = servicios.GetRequiredService<IFechaOperativa>().Hoy;
        var db = servicios.GetRequiredService<SicafinDbContext>();
        if (db.PeriodosContables.Any(p => p.Anio == hoy.Year && p.Mes == hoy.Month))
            return;

        db.PeriodosContables.Add(PeriodoContable.Crear(hoy.Year, hoy.Month));
        db.SaveChanges();
    }

    protected static async Task<Resultado<T>> Rejected<T>(BootstrapResult boot,
        Func<Task<Resultado<T>>> operation, string expectedError, params string[] allowedChanges)
    {
        string[] excluded = ["AuditoriaComandos", .. allowedChanges];
        var before = await Snapshot(boot, excluded);
        var result = await operation();
        Assert.False(result.EsExitoso);
        Assert.Contains(result.Errores, e => e.Mensaje.Contains(expectedError, StringComparison.OrdinalIgnoreCase));
        Assert.Equal(before, await Snapshot(boot, excluded));
        return result;
    }

    protected static async Task<string[]> Snapshot(BootstrapResult boot, params string[] excluded)
    {
        using var scope = boot.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
        return await Snapshot((SqliteConnection)db.Database.GetDbConnection(), excluded);
    }

    protected static async Task<string[]> Snapshot(SqliteConnection connection, params string[] excluded)
    {
        var close = connection.State != System.Data.ConnectionState.Open;
        if (close) await connection.OpenAsync();
        try
        {
            var tables = new List<string>();
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' ORDER BY name";
                using var reader = await command.ExecuteReaderAsync();
                while (await reader.ReadAsync()) tables.Add(reader.GetString(0));
            }
            var rows = new List<string>();
            foreach (var table in tables.Where(t => !excluded.Contains(t)))
            {
                using var command = connection.CreateCommand();
                command.CommandText = "SELECT * FROM \"" + table.Replace("\"", "\"\"") + "\"";
                using var reader = await command.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    var values = new object[reader.FieldCount];
                    reader.GetValues(values);
                    rows.Add(table + ":" + JsonSerializer.Serialize(values.Select(v => v is DBNull ? null : v)));
                }
            }
            return rows.Order(StringComparer.Ordinal).ToArray();
        }
        finally { if (close) await connection.CloseAsync(); }
    }

    public void Dispose()
    {
        foreach (var resource in resources.AsEnumerable().Reverse())
        {
            try { resource.Boot.Dispose(); }
            finally
            {
                using var connection = new SqliteConnection(resource.Connection);
                SqliteConnection.ClearPool(connection);
                var full = Path.GetFullPath(resource.Directory);
                var temp = Path.GetFullPath(Path.GetTempPath());
                Assert.StartsWith(temp, full, StringComparison.OrdinalIgnoreCase);
                Assert.StartsWith("sicafin-e2e", Path.GetFileName(full));
                if (Directory.Exists(full)) Directory.Delete(full, recursive: true);
            }
        }
        GC.SuppressFinalize(this);
    }
}
