using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Contabilidad;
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
        Assert.Equal(0, await _context.MapeosRolProducto.CountAsync());
        Assert.Equal(0, await _context.MapeosRolCredito.CountAsync());
        Assert.Equal(0, await _context.MapeosRolAporte.CountAsync());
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
    public async Task PlanDePrueba_TodaActividadYRolApuntanACuentasUsables()
    {
        await InicializadorBaseDatos.InicializarAsync(_context, "admin123");
        PlanContablePrueba.Aplicar(_context);

        // Una cuenta inexistente, agrupadora o inactiva rechazaría la operación en caja.
        var usables = (await _context.CuentasContables.Where(c => c.Posteable && c.Activa)
            .Select(c => c.Codigo).ToListAsync()).ToHashSet();
        var actividades = await _context.MapeosActividadFinanciera.ToListAsync();
        Assert.Contains(actividades, a => a.Actividad == ActividadFinanciera.FondoOrigen);
        Assert.Contains(actividades, a => a.Actividad == ActividadFinanciera.DividendosPorPagar);
        Assert.Contains(actividades, a => a.Actividad == ActividadFinanciera.ExcedentesPorDistribuir);
        Assert.All(actividades, a =>
            Assert.True(usables.Contains(a.CuentaCodigo), $"{a.Actividad}: {a.CuentaCodigo} no es usable"));

        var cuentasDeRoles = PlanContablePrueba.RolesAhorro.Select(r => r.CuentaCodigo)
            .Concat(PlanContablePrueba.RolesCredito.Select(r => r.CuentaCodigo))
            .Concat(PlanContablePrueba.RolesAporte.Select(r => r.CuentaCodigo))
            .Distinct();
        Assert.All(cuentasDeRoles, c => Assert.True(usables.Contains(c), $"El rol apunta a {c}, que no es usable"));
    }
}
