using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SICAFIN.Infrastructure;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Persistencia;

/// <summary>
/// Verifica el arranque: sucursal única, roles base, admin inicial e
/// idempotencia. La clave del admin nunca queda en texto plano.
/// </summary>
public sealed class InicializadorTests : IDisposable
{
    private readonly SqliteConnection _conexion;
    private readonly SicafinDbContext _context;

    public InicializadorTests()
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
    public async Task Inicializar_CreaSucursalRolesYAdmin()
    {
        await InicializadorBaseDatos.InicializarAsync(_context, "admin123");

        var sucursales = await _context.Sucursales.ToListAsync();
        var roles = await _context.Roles.OrderBy(r => r.Nombre).ToListAsync();
        var admin = await _context.Usuarios.FirstOrDefaultAsync(u => u.Codigo == "admin");

        var unica = Assert.Single(sucursales);
        Assert.Equal("01", unica.Codigo);
        Assert.Equal(
            ["Administrador", "Cajero", "Contador", "Gerente"],
            roles.Select(r => r.Nombre));
        Assert.NotNull(admin);
        Assert.NotEqual("admin123", admin.HashClave);
        Assert.False(string.IsNullOrWhiteSpace(admin.Salt));
    }

    [Fact]
    public async Task Inicializar_EsIdempotente()
    {
        await InicializadorBaseDatos.InicializarAsync(_context, "admin123");
        await InicializadorBaseDatos.InicializarAsync(_context, "otra-clave");

        Assert.Equal(1, await _context.Sucursales.CountAsync());
        Assert.Equal(4, await _context.Roles.CountAsync());
        Assert.Equal(1, await _context.Usuarios.CountAsync(u => u.Codigo == "admin"));
    }
}
