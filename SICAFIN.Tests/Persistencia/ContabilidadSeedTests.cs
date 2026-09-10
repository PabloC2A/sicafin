using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SICAFIN.Infrastructure;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Persistencia;

/// <summary>
/// Verifica que el arranque siembra plan contable, mapeos y período actual.
/// </summary>
public sealed class ContabilidadSeedTests : IDisposable
{
    private readonly SqliteConnection _conexion;
    private readonly SicafinDbContext _context;

    public ContabilidadSeedTests()
    {
        _conexion = new SqliteConnection("DataSource=:memory:");
        _conexion.Open();
        var opciones = new DbContextOptionsBuilder<SicafinDbContext>()
            .UseSqlite(_conexion)
            .Options;
        _context = new SicafinDbContext(opciones);
    }

    public void Dispose()
    {
        _context.Dispose();
        _conexion.Dispose();
    }

    [Fact]
    public async Task Inicializar_SiembraPlanMapeosYPeriodo()
    {
        await InicializadorBaseDatos.InicializarAsync(_context, "admin123");
        Assert.Equal(63, await _context.CuentasContables.CountAsync());

        Assert.Equal(22, await _context.MapeosContables.CountAsync());

        var ahorro = await _context.CuentasContables
            .FirstOrDefaultAsync(c => c.Codigo == "2.1.01.35.05");
        Assert.NotNull(ahorro);
        Assert.True(ahorro.Posteable);

        var mapeo = await _context.MapeosContables
            .FirstOrDefaultAsync(m => m.Operacion == "DEAH");
        Assert.NotNull(mapeo);
        Assert.Equal("1.1.01.05.05", mapeo.CuentaDebeCodigo);
        Assert.Equal("2.1.01.35.05", mapeo.CuentaHaberCodigo);

        var hoy = DateOnly.FromDateTime(DateTime.UtcNow);
        var periodo = await _context.PeriodosContables
            .FirstOrDefaultAsync(p => p.Anio == hoy.Year && p.Mes == hoy.Month);
        Assert.NotNull(periodo);
        Assert.True(periodo.Abierto);
    }
}
