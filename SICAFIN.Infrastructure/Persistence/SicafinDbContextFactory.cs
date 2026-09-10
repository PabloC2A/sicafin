using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace SICAFIN.Infrastructure.Persistence;

/// <summary>Factoría de diseño para migraciones (dotnet ef).</summary>
public sealed class SicafinDbContextFactory : IDesignTimeDbContextFactory<SicafinDbContext>
{
    public SicafinDbContext CreateDbContext(string[] args)
    {
        var opciones = new DbContextOptionsBuilder<SicafinDbContext>()
            .UseSqlite(RutaBaseDatos.Predeterminada())
            .Options;
        return new SicafinDbContext(opciones);
    }
}
