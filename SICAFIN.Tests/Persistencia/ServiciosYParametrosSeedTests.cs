using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SICAFIN.Infrastructure;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Persistencia;

/// <summary>
/// Nivel 1: hijos del Nivel 0 (propiedades, parámetros, jerarquía).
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
    public async Task Inicializar_SiembraHijosDelNivel0()
    {
        await InicializadorBaseDatos.InicializarAsync(_context, "admin123");

        var smtp = await _context.ServiciosExternos.FirstAsync(s => s.Nombre == "SMTP-CAJA");
        Assert.Equal(3, smtp.Propiedades.Count);
        Assert.DoesNotContain(smtp.Propiedades, p => p.Clave == "PASSWORD");

        var mora = await _context.ProcesosProgramados.FirstAsync(p => p.Nombre == "MORA-DIARIA");
        Assert.Equal("0", mora.ValorParametro("TOLERANCIA"));
        Assert.Equal("USD", mora.ValorParametro("MONEDA"));

        var interes = await _context.ProcesosProgramados.FirstAsync(p => p.Nombre == "INTERES-AHORRO-MENSUAL");
        Assert.Equal("30", interes.ValorParametro("FECHA_CIERRE"));
        Assert.Equal("01", interes.ValorParametro("OFICINA"));

        var matriz = await _context.Sucursales.FirstAsync(s => s.Codigo == "01");
        Assert.True(matriz.EsMatriz);
        Assert.Null(matriz.PadreId);
    }

    [Fact]
    public async Task Inicializar_EsIdempotenteEnHijos()
    {
        await InicializadorBaseDatos.InicializarAsync(_context, "admin123");
        await InicializadorBaseDatos.InicializarAsync(_context, "admin123");

        var smtp = await _context.ServiciosExternos.FirstAsync(s => s.Nombre == "SMTP-CAJA");
        Assert.Equal(3, smtp.Propiedades.Count);

        var mora = await _context.ProcesosProgramados.FirstAsync(p => p.Nombre == "MORA-DIARIA");
        Assert.Equal(2, mora.Parametros.Count);
    }
}
