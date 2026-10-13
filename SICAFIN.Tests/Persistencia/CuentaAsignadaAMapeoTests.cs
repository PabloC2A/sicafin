using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Infrastructure.Persistence;
using SICAFIN.Infrastructure.Persistence.Contabilidad;

namespace SICAFIN.Tests.Persistencia;

/// <summary>
/// Una cuenta asignada a un rol o actividad no se puede desactivar: toda operación que dependa de ella dejaría de
/// asentarse. La consulta debe mirar todos los lugares donde una cuenta puede quedar asignada.
/// </summary>
public sealed class CuentaAsignadaAMapeoTests : IDisposable
{
    private readonly SqliteConnection _conexion;
    private readonly SicafinDbContext _context;

    public CuentaAsignadaAMapeoTests()
    {
        _conexion = new SqliteConnection("DataSource=:memory:");
        _conexion.Open();
        _context = new SicafinDbContext(new DbContextOptionsBuilder<SicafinDbContext>().UseSqlite(_conexion).Options);
        _context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        _context.Dispose();
        _conexion.Dispose();
    }

    private Task<bool> EstaAsignada(string codigo) =>
        new CuentaContableRepositorio(_context).EstaAsignadaAMapeoAsync(codigo);

    [Fact]
    public async Task CuentaSinAsignar_NoEstaAsignada()
    {
        Assert.False(await EstaAsignada("1.9.99.99.99"));
    }

    [Fact]
    public async Task RolDeAhorro_AsignaLaCuenta()
    {
        _context.MapeosRolProducto.Add(MapeoRolProducto.Crear(Guid.CreateVersion7(), RolContableAhorro.Control, "2.1.01.35.05"));
        await _context.SaveChangesAsync();

        Assert.True(await EstaAsignada("2.1.01.35.05"));
    }

    [Fact]
    public async Task RolDeCredito_AsignaLaCuenta()
    {
        _context.MapeosRolCredito.Add(
            MapeoRolCredito.Crear(Guid.CreateVersion7(), RolContableCredito.CarteraDeCreditos, "1.4.02.05"));
        await _context.SaveChangesAsync();

        Assert.True(await EstaAsignada("1.4.02.05"));
    }

    [Fact]
    public async Task RolDeAporte_AsignaLaCuenta()
    {
        _context.MapeosRolAporte.Add(
            MapeoRolAporte.Crear(Guid.CreateVersion7(), RolContableAporte.CapitalSocial, "3.1.03.05.05"));
        await _context.SaveChangesAsync();

        Assert.True(await EstaAsignada("3.1.03.05.05"));
    }

    [Fact]
    public async Task ActividadFinanciera_AsignaLaCuenta()
    {
        _context.MapeosActividadFinanciera.Add(
            MapeoActividadFinanciera.Crear(ActividadFinanciera.ExcedentesPorDistribuir, "3.6.01.05"));
        await _context.SaveChangesAsync();

        Assert.True(await EstaAsignada("3.6.01.05"));
    }

    [Fact]
    public async Task CuentaDeIngresoDeUnCargo_AsignaLaCuenta()
    {
        _context.Cargos.Add(Cargo.Crear("Inscripción", 5m, AplicaCargoA.Cliente, MomentoCargo.Inscripcion,
            cuentaIngresoCodigo: "5.4.90.05.05"));
        await _context.SaveChangesAsync();

        Assert.True(await EstaAsignada("5.4.90.05.05"));
    }
}
