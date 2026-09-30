using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Infrastructure;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Persistencia;

/// <summary>
/// Verifica que el arranque siembra todo el Nivel 0 y que los UNIQUE frenan duplicados.
/// </summary>
public sealed class CatalogosSeedTests : IDisposable
{
    private readonly SqliteConnection _conexion;
    private readonly SicafinDbContext _context;

    public CatalogosSeedTests()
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
    public async Task Inicializar_SiembraTodoElNivel0()
    {
        await InicializadorBaseDatos.InicializarAsync(_context, "admin123");

        Assert.Equal(4, await _context.Configuraciones.CountAsync());
        Assert.NotNull(await _context.Configuraciones.FirstOrDefaultAsync(c => c.Clave == "DIAS_GRACIA_MORA"));
        Assert.NotNull(await _context.Configuraciones.FirstOrDefaultAsync(c => c.Clave == "INICIO_ANIO_FISCAL"));

        Assert.Equal(1, await _context.Monedas.CountAsync());
        Assert.Equal(2, await _context.Fondos.CountAsync());
        Assert.Equal(2, await _context.GruposImpuestos.CountAsync());
        Assert.Equal(3, await _context.CanastasMora.CountAsync());
        Assert.Equal(9, await _context.RangosMora.CountAsync());
        Assert.Equal(1, await _context.Calendario.CountAsync());
        Assert.Equal(3, await _context.ServiciosExternos.CountAsync());
        Assert.Equal(5, await _context.ProcesosProgramados.CountAsync());
        Assert.Equal(0, await _context.ResumenesAnuales.CountAsync());

        var iva = await _context.GruposImpuestos.FirstAsync(g => g.Nombre == "IVA");
        Assert.Single(iva.Tramos);
        Assert.Equal(15m, iva.Tramos[0].Porcentaje);
        Assert.Equal("1.1.01.05.05", iva.Tramos[0].CuentaDebeCodigo);
        Assert.Equal("2.5.05.05", iva.Tramos[0].CuentaHaberCodigo);

        var ivaPorPagar = await _context.CuentasContables.FirstOrDefaultAsync(c => c.Codigo == "2.5.05.05");
        Assert.NotNull(ivaPorPagar);
        Assert.True(ivaPorPagar.Posteable);
        Assert.NotNull(await _context.CuentasContables.FirstOrDefaultAsync(c => c.Codigo == "2.5.05.10"));

        var d = await _context.RangosMora.FirstAsync(r => r.Codigo == "D");
        Assert.Equal(361, d.DiasDesde);
        Assert.Null(d.DiasHasta);
    }

    [Fact]
    public async Task Inicializar_EsIdempotente()
    {
        await InicializadorBaseDatos.InicializarAsync(_context, "admin123");
        await InicializadorBaseDatos.InicializarAsync(_context, "admin123");

        Assert.Equal(1, await _context.Monedas.CountAsync());
        Assert.Equal(9, await _context.RangosMora.CountAsync());
        Assert.Equal(5, await _context.ProcesosProgramados.CountAsync());
    }

    [Fact]
    public async Task MonedaDuplicada_RebotaPorUnique()
    {
        await InicializadorBaseDatos.InicializarAsync(_context, "admin123");
        await _context.Monedas.AddAsync(Moneda.Crear("USD", "Otra"));

        await Assert.ThrowsAsync<DbUpdateException>(() => _context.SaveChangesAsync());
    }
}
