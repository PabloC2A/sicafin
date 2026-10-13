using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SICAFIN.Infrastructure;
using SICAFIN.Infrastructure.Persistence;
using SICAFIN.Tests.Soporte;

namespace SICAFIN.Tests.Persistencia;

/// <summary>
/// El arranque no trae plan contable ni mapeos: los configura el contador en cada instalación. Solo siembra el período
/// actual. El plan de prueba (<see cref="PlanContablePrueba"/>) es aparte y debe ser coherente: todo mapeo apunta a
/// cuentas que existen, son de detalle y están activas.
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
    public async Task Inicializar_NoSiembraPlanNiMapeosSoloElPeriodo()
    {
        await InicializadorBaseDatos.InicializarAsync(_context, "admin123");

        Assert.Equal(0, await _context.CuentasContables.CountAsync());
        Assert.Equal(0, await _context.MapeosContables.CountAsync());
        Assert.Equal(0, await _context.MapeosActividadFinanciera.CountAsync());
        Assert.Equal(0, await _context.MapeosMedioPagoCuenta.CountAsync());

        // La misma hora que usa el seed (local, como la fecha operativa): con UTC, entre las 19:00 y las 23:59 del
        // último día del mes esta prueba esperaba el período del mes siguiente.
        var hoy = DateOnly.FromDateTime(DateTime.Now);
        var periodo = await _context.PeriodosContables
            .FirstOrDefaultAsync(p => p.Anio == hoy.Year && p.Mes == hoy.Month);
        Assert.NotNull(periodo);
        Assert.True(periodo.Abierto);
    }

    [Fact]
    public async Task PlanDePrueba_TodoMapeoApuntaACuentasUsables()
    {
        await InicializadorBaseDatos.InicializarAsync(_context, "admin123");
        PlanContablePrueba.Aplicar(_context);

        var mapeo = await _context.MapeosContables.FirstOrDefaultAsync(m => m.Operacion == "INGR");
        Assert.NotNull(mapeo);
        Assert.Equal("1.1.01.05.05", mapeo.CuentaDebeCodigo);
        Assert.Equal("5.4.90.05.05", mapeo.CuentaHaberCodigo);

        // Un mapeo que apunte a una cuenta inexistente, agrupadora o inactiva rechazaría la operación en caja.
        var usables = (await _context.CuentasContables.Where(c => c.Posteable && c.Activa)
            .Select(c => c.Codigo).ToListAsync()).ToHashSet();
        var mapeos = await _context.MapeosContables.ToListAsync();
        Assert.NotEmpty(mapeos);
        Assert.All(mapeos, m =>
        {
            Assert.True(usables.Contains(m.CuentaDebeCodigo), $"{m.Operacion}: debe {m.CuentaDebeCodigo} no es usable");
            Assert.True(usables.Contains(m.CuentaHaberCodigo), $"{m.Operacion}: haber {m.CuentaHaberCodigo} no es usable");
        });
    }
}
