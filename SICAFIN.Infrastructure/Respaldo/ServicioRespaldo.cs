using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Respaldo;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Respaldo;

/// <summary>
/// Respaldo cifrado y consistente del libro SQLite. La cajera lo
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
        var destino = Path.Combine(destinoDir, $"sicafin-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.db");
        var template = _context.Database.GetDbConnection().ConnectionString;
        var source = new SqliteConnectionStringBuilder(template).DataSource;
        await Task.Run(() => { ct.ThrowIfCancellationRequested(); GestorRespaldosLocales.Copiar(template, source, destino); }, ct);
        return destino;
    }
}
