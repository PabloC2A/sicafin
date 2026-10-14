using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Productos;
using SICAFIN.Infrastructure.Persistence;
using SICAFIN.Infrastructure.Seeds;

namespace SICAFIN.Tests.Persistencia;

/// <summary>
/// Al arrancar, un producto activo sin los roles requeridos queda sin habilitar; el que los tiene completos sigue activo y
/// el ya desactivado no se toca.
/// </summary>
public sealed class HabilitacionDeProductosTests : IDisposable
{
    private readonly SqliteConnection _conexion;
    private readonly SicafinDbContext _context;

    public HabilitacionDeProductosTests()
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

    private ProductoAhorro Nuevo(string nombre, string corto, bool activo, params RolContableAhorro[] roles)
    {
        var producto = ProductoAhorro.Crear(nombre, corto, TipoProductoAhorro.Vista, 2m);
        if (activo)
            producto.Habilitar();
        _context.ProductosAhorro.Add(producto);
        foreach (var rol in roles)
            _context.MapeosRolProducto.Add(MapeoRolProducto.Crear(producto.Id, rol, "1.1.01.05.05"));
        return producto;
    }

    [Fact]
    public async Task ActivoSinRoles_QuedaSinHabilitar()
    {
        var sinRoles = Nuevo("Sin roles", "SRL1", activo: true);
        await _context.SaveChangesAsync();

        await HabilitacionDeProductos.ReconciliarAsync(_context);

        Assert.False((await _context.ProductosAhorro.AsNoTracking().SingleAsync(p => p.Id == sinRoles.Id)).Activo);
    }

    [Fact]
    public async Task ElQueDejaElSistemaQuedaPendiente_YElQueRetiroUnaPersonaQuedaDesactivado()
    {
        var porElSistema = Nuevo("Sin roles", "SRL2", activo: true);
        var porUnaPersona = Nuevo("Retirado", "RET1", activo: true);
        porUnaPersona.Desactivar("Fuera de vigencia");
        await _context.SaveChangesAsync();

        await HabilitacionDeProductos.ReconciliarAsync(_context);

        var sistema = await _context.ProductosAhorro.AsNoTracking().SingleAsync(p => p.Id == porElSistema.Id);
        var persona = await _context.ProductosAhorro.AsNoTracking().SingleAsync(p => p.Id == porUnaPersona.Id);
        Assert.Equal(EstadoProducto.SinHabilitar, sistema.Estado);
        Assert.Equal(EstadoProducto.Desactivado, persona.Estado);
    }

    [Fact]
    public async Task ActivoConRolesCompletos_SigueActivo()
    {
        var completo = Nuevo("Completo", "CMP1", activo: true, [.. RolContableAhorroExtensiones.Requeridos(false)]);
        await _context.SaveChangesAsync();

        await HabilitacionDeProductos.ReconciliarAsync(_context);

        Assert.True((await _context.ProductosAhorro.AsNoTracking().SingleAsync(p => p.Id == completo.Id)).Activo);
    }

    [Fact]
    public async Task ActivoConRolesIncompletos_QuedaSinHabilitar_YNoSeTocaElDesactivado()
    {
        var incompleto = Nuevo("Incompleto", "INC1", activo: true, RolContableAhorro.Control);
        var desactivado = Nuevo("Desactivado", "DES1", activo: false, [.. RolContableAhorroExtensiones.Requeridos(false)]);
        await _context.SaveChangesAsync();

        await HabilitacionDeProductos.ReconciliarAsync(_context);
        await HabilitacionDeProductos.ReconciliarAsync(_context); // idempotente

        Assert.False((await _context.ProductosAhorro.AsNoTracking().SingleAsync(p => p.Id == incompleto.Id)).Activo);
        Assert.False((await _context.ProductosAhorro.AsNoTracking().SingleAsync(p => p.Id == desactivado.Id)).Activo);
    }

    private ProductoCredito NuevoCredito(string nombre, bool activo, params RolContableCredito[] roles)
    {
        var producto = ProductoCredito.Crear(nombre, 18m, 100m, 5000m, 24);
        if (activo)
            producto.Habilitar();
        _context.ProductosCredito.Add(producto);
        foreach (var rol in roles)
            _context.MapeosRolCredito.Add(MapeoRolCredito.Crear(producto.Id, rol, "1.1.01.05.05"));
        return producto;
    }

    [Fact]
    public async Task Credito_ActivoSinRolesOIncompleto_QuedaSinHabilitar_YElCompletoSigue()
    {
        var sinRoles = NuevoCredito("Sin roles", activo: true);
        var incompleto = NuevoCredito("Incompleto", activo: true, RolContableCredito.CarteraDeCreditos);
        var completo = NuevoCredito("Completo", activo: true, [.. RolContableCreditoExtensiones.Requeridos]);
        await _context.SaveChangesAsync();

        await HabilitacionDeProductos.ReconciliarAsync(_context);
        await HabilitacionDeProductos.ReconciliarAsync(_context); // idempotente

        Assert.False((await _context.ProductosCredito.AsNoTracking().SingleAsync(p => p.Id == sinRoles.Id)).Activo);
        Assert.False((await _context.ProductosCredito.AsNoTracking().SingleAsync(p => p.Id == incompleto.Id)).Activo);
        Assert.True((await _context.ProductosCredito.AsNoTracking().SingleAsync(p => p.Id == completo.Id)).Activo);
    }

    private ProductoAporte NuevoAporte(string nombre, bool activo, params RolContableAporte[] roles)
    {
        var producto = ProductoAporte.Crear(nombre, 10m);
        if (activo)
            producto.Habilitar();
        _context.ProductosAporte.Add(producto);
        foreach (var rol in roles)
            _context.MapeosRolAporte.Add(MapeoRolAporte.Crear(producto.Id, rol, "1.1.01.05.05"));
        return producto;
    }

    [Fact]
    public async Task Aporte_ActivoSinRolesOIncompleto_QuedaSinHabilitar_YElCompletoSigue()
    {
        var sinRoles = NuevoAporte("Sin roles", activo: true);
        var incompleto = NuevoAporte("Incompleto", activo: true, RolContableAporte.ReferenciaFondos);
        var completo = NuevoAporte("Completo", activo: true, [.. RolContableAporteExtensiones.Requeridos]);
        await _context.SaveChangesAsync();

        await HabilitacionDeProductos.ReconciliarAsync(_context);
        await HabilitacionDeProductos.ReconciliarAsync(_context); // idempotente

        Assert.False((await _context.ProductosAporte.AsNoTracking().SingleAsync(p => p.Id == sinRoles.Id)).Activo);
        Assert.False((await _context.ProductosAporte.AsNoTracking().SingleAsync(p => p.Id == incompleto.Id)).Activo);
        Assert.True((await _context.ProductosAporte.AsNoTracking().SingleAsync(p => p.Id == completo.Id)).Activo);
    }

    [Fact]
    public async Task Credito_FondosSoloPorCanal_NoCuentaComoRolCompleto()
    {
        var producto = ProductoCredito.Crear("Solo canal", 18m, 100m, 5000m, 24);
        producto.Habilitar();
        _context.ProductosCredito.Add(producto);
        foreach (var rol in RolContableCreditoExtensiones.Requeridos)
            _context.MapeosRolCredito.Add(MapeoRolCredito.Crear(
                producto.Id, rol, "1.1.01.05.05",
                rol == RolContableCredito.ReferenciaFondos ? Guid.CreateVersion7() : null));
        await _context.SaveChangesAsync();

        await HabilitacionDeProductos.ReconciliarAsync(_context);

        Assert.False((await _context.ProductosCredito.AsNoTracking().SingleAsync(p => p.Id == producto.Id)).Activo);
    }
}
