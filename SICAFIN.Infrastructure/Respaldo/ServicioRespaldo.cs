using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Respaldo;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Respaldo;

/// <summary>
/// Respaldo del libro SQLite (VACUUM INTO + copia timestamped). La cajera lo
/// invoca al cierre; el archivo queda en AppData/Sicafin/respaldos.
/// </summary>
public sealed class ServicioRespaldo : IServicioRespaldo
{
    private readonly SicafinDbContext _context;

    public ServicioRespaldo(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<string> CrearAsync(string destinoDir, CancellationToken ct = default)
    {
        Directory.CreateDirectory(destinoDir);
        var destino = Path.Combine(destinoDir, $"sicafin-{DateTime.UtcNow:yyyyMMdd-HHmmss}.db");

        var conexion = (SqliteConnection)_context.Database.GetDbConnection();
        var cerrar = false;
        if (conexion.State != System.Data.ConnectionState.Open)
        {
            await conexion.OpenAsync(ct);
            cerrar = true;
        }

        try
        {
            using var comando = conexion.CreateCommand();
            comando.CommandText = $"VACUUM INTO '{destino.Replace("'", "''")}'";
            await comando.ExecuteNonQueryAsync(ct);
        }
        finally
        {
            if (cerrar)
                await conexion.CloseAsync();
        }

        return destino;
    }
}
