using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SICAFIN.Infrastructure;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Persistencia;

/// <summary>
/// Nivel 1: hijos del Nivel 0 (parámetros de proceso y jerarquía de sucursales). El arranque no trae valores de la caja
/// ni servicios externos: los campos existen y quedan vacíos hasta que la caja los configure.
/// </summary>
public sealed class ServiciosYParametrosSeedTests : IDisposable
{
    private readonly SqliteConnection _conexion;
    private readonly SicafinDbContext _context;

    public ServiciosYParametrosSeedTests()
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
    public async Task Inicializar_NoTraeServiciosNiValoresDeLaCaja()
    {
        await InicializadorBaseDatos.InicializarAsync(_context, "admin123");

        Assert.Equal(0, await _context.ServiciosExternos.CountAsync());

        var mora = await _context.ProcesosProgramados.FirstAsync(p => p.Nombre == "MORA-DIARIA");
        Assert.Null(mora.ValorParametro("TOLERANCIA"));
        Assert.Equal("USD", mora.ValorParametro("MONEDA"));

        var interes = await _context.ProcesosProgramados.FirstAsync(p => p.Nombre == "INTERES-AHORRO-MENSUAL");
        Assert.Null(interes.ValorParametro("FECHA_CIERRE"));
        Assert.Null(interes.ValorParametro("OFICINA"));

        var nombre = await _context.Configuraciones.FirstAsync(c => c.Clave == "NOMBRE_CAJA");
        Assert.Equal("", nombre.Valor);
        var gracia = await _context.Configuraciones.FirstAsync(c => c.Clave == "DIAS_GRACIA_MORA");
        Assert.Equal("", gracia.Valor);

        var matriz = await _context.Sucursales.FirstAsync(s => s.Codigo == "01");
        Assert.True(matriz.EsMatriz);
        Assert.Null(matriz.PadreId);
    }

    [Fact]
    public async Task Inicializar_EsIdempotenteEnHijos()
    {
        await InicializadorBaseDatos.InicializarAsync(_context, "admin123");
        await InicializadorBaseDatos.InicializarAsync(_context, "admin123");

        Assert.Equal(0, await _context.ServiciosExternos.CountAsync());

        var mora = await _context.ProcesosProgramados.FirstAsync(p => p.Nombre == "MORA-DIARIA");
        Assert.Single(mora.Parametros);
    }
}
