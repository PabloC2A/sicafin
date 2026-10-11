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

        var ahorro = await _context.CuentasContables
            .FirstOrDefaultAsync(c => c.Codigo == "2.1.01.35.05");
        Assert.NotNull(ahorro);
        Assert.True(ahorro.Posteable);

        var mapeo = await _context.MapeosContables
            .FirstOrDefaultAsync(m => m.Operacion == "DEAH");
        Assert.NotNull(mapeo);
        Assert.Equal("1.1.01.05.05", mapeo.CuentaDebeCodigo);
        Assert.Equal("2.1.01.35.05", mapeo.CuentaHaberCodigo);

        // En lugar de contar filas (se rompía cada vez que el seed crecía): todo mapeo sembrado apunta a cuentas que
        // existen en el plan sembrado, de detalle y activas; si no, la operación se rechazaría en caja.
        var usables = (await _context.CuentasContables.Where(c => c.Posteable && c.Activa)
            .Select(c => c.Codigo).ToListAsync()).ToHashSet();
        var mapeos = await _context.MapeosContables.ToListAsync();
        Assert.NotEmpty(mapeos);
        Assert.All(mapeos, m =>
        {
            Assert.True(usables.Contains(m.CuentaDebeCodigo), $"{m.Operacion}: debe {m.CuentaDebeCodigo} no es usable");
            Assert.True(usables.Contains(m.CuentaHaberCodigo), $"{m.Operacion}: haber {m.CuentaHaberCodigo} no es usable");
        });

        // La misma hora que usa el seed (local, como la fecha operativa): con UTC, entre las 19:00 y las 23:59 del
        // último día del mes esta prueba esperaba el período del mes siguiente.
        var hoy = DateOnly.FromDateTime(DateTime.Now);
        var periodo = await _context.PeriodosContables
            .FirstOrDefaultAsync(p => p.Anio == hoy.Year && p.Mes == hoy.Month);
        Assert.NotNull(periodo);
        Assert.True(periodo.Abierto);
    }
}
