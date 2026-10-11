using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Productos;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Persistencia;

/// <summary>
/// Los términos y la inactividad del producto se guardan en columnas del propio producto y la cuenta guarda su foto
/// en las suyas: cambiar el producto después no toca la cuenta, que es la regla de <c>SavingsAccount</c> de Fineract.
/// </summary>
public sealed class ProductoAhorroTerminosPersistenciaTests : IDisposable
{
    private readonly SqliteConnection _conexion;
    private readonly DbContextOptions<SicafinDbContext> _opciones;

    public ProductoAhorroTerminosPersistenciaTests()
    {
        _conexion = new SqliteConnection("DataSource=:memory:");
        _conexion.Open();
        _opciones = new DbContextOptionsBuilder<SicafinDbContext>().UseSqlite(_conexion).Options;
        using var contexto = Nuevo();
        contexto.Database.EnsureCreated();
    }

    public void Dispose() => _conexion.Dispose();

    private SicafinDbContext Nuevo() => new(_opciones);

    private static TerminosAhorro TerminosCompletos() => TerminosAhorro.Crear(
        capitalizacion: PeriodoCapitalizacion.Diaria, abono: PeriodoAbono.AniversarioSemestral,
        metodoSaldo: MetodoSaldoInteres.SaldoPromedioDiario, diasDelAnio: 360, saldoMinimoApertura: 50m,
        bloqueoFrecuencia: 3, bloqueoUnidad: UnidadBloqueo.Meses, comisionRetiroEnTransferencias: true,
        permiteSobregiro: true, limiteSobregiro: 200m, tasaSobregiroAnual: 18.5m, saldoMinimoInteresSobregiro: 10m,
        exigeSaldoMinimo: true, saldoMinimoRequerido: 20m, permiteGravamen: true, limiteGravamen: 500m,
        saldoMinimoParaInteres: 5m);

    [Fact]
    public async Task ProductoConTodosLosTerminos_SeGuardaYSeLeeIgual()
    {
        var terminos = TerminosCompletos();
        var inactividad = InactividadAhorro.Crear(true, 90, 180, 365);
        Guid id;
        await using (var escritura = Nuevo())
        {
            var producto = ProductoAhorro.Crear("Vista plus", "VPLU", TipoProductoAhorro.Vista, 3m,
                terminos: terminos, inactividad: inactividad);
            id = producto.Id;
            escritura.ProductosAhorro.Add(producto);
            await escritura.SaveChangesAsync();
        }

        await using var lectura = Nuevo();
        var leido = await lectura.ProductosAhorro.AsNoTracking().SingleAsync(p => p.Id == id);

        Assert.Equal(terminos, leido.Terminos);
        Assert.Equal(inactividad, leido.Inactividad);
        Assert.Equal("VPLU", leido.NombreCorto);
        Assert.Equal(50m, leido.SaldoMinimoApertura);
    }

    [Fact]
    public async Task ProductoConTerminosPorDefecto_ConservaLosNulosDelBloqueoYLaInactividad()
    {
        Guid id;
        await using (var escritura = Nuevo())
        {
            var producto = ProductoAhorro.Crear("Simple", "SIMP", TipoProductoAhorro.Vista, 1m);
            id = producto.Id;
            escritura.ProductosAhorro.Add(producto);
            await escritura.SaveChangesAsync();
        }

        await using var lectura = Nuevo();
        var leido = await lectura.ProductosAhorro.AsNoTracking().SingleAsync(p => p.Id == id);

        Assert.Null(leido.Terminos.BloqueoFrecuencia);
        Assert.Null(leido.Terminos.BloqueoUnidad);
        Assert.Equal(InactividadAhorro.Ninguna, leido.Inactividad);
        Assert.Equal(TerminosAhorro.PorDefecto, leido.Terminos);
    }

    [Fact]
    public async Task LaCuentaGuardaSuFoto_YCambiarElProductoNoLaToca()
    {
        var original = TerminosCompletos();
        Guid productoId, cuentaId;
        await using (var escritura = Nuevo())
        {
            var producto = ProductoAhorro.Crear("Vista plus", "VPLU", TipoProductoAhorro.Vista, 3m, terminos: original);
            var cuenta = CuentaAhorro.Abrir("AHO-01-000001", Guid.CreateVersion7(), producto.Id, Guid.CreateVersion7(),
                producto.TasaInteresAnual, new DateOnly(2026, 10, 1), terminos: producto.Terminos);
            productoId = producto.Id;
            cuentaId = cuenta.Id;
            escritura.ProductosAhorro.Add(producto);
            escritura.CuentasAhorro.Add(cuenta);
            await escritura.SaveChangesAsync();
        }

        var nuevos = TerminosAhorro.Crear(abono: PeriodoAbono.Anual, saldoMinimoApertura: 10m);
        await using (var cambio = Nuevo())
        {
            var producto = await cambio.ProductosAhorro.SingleAsync(p => p.Id == productoId);
            producto.Actualizar("Vista plus", "VPLU", null, 4m, nuevos, InactividadAhorro.Ninguna);
            await cambio.SaveChangesAsync();
        }

        await using var lectura = Nuevo();
        var productoLeido = await lectura.ProductosAhorro.AsNoTracking().SingleAsync(p => p.Id == productoId);
        var cuentaLeida = await lectura.CuentasAhorro.AsNoTracking().SingleAsync(c => c.Id == cuentaId);

        Assert.Equal(nuevos, productoLeido.Terminos);
        Assert.Equal(original, cuentaLeida.Terminos);
        Assert.Equal(3m, cuentaLeida.TasaPactada);
    }

    [Fact]
    public async Task DosCuentasDelMismoProducto_GuardanCadaUnaSuFoto()
    {
        // EF no admite que dos dueños compartan el mismo objeto de valor: cada cuenta guarda su propia copia.
        var terminos = TerminosCompletos();
        await using (var escritura = Nuevo())
        {
            var producto = ProductoAhorro.Crear("Vista plus", "VPLU", TipoProductoAhorro.Vista, 3m, terminos: terminos);
            escritura.ProductosAhorro.Add(producto);
            for (var n = 1; n <= 2; n++)
                escritura.CuentasAhorro.Add(CuentaAhorro.Abrir($"AHO-01-00000{n}", Guid.CreateVersion7(), producto.Id,
                    Guid.CreateVersion7(), 3m, new DateOnly(2026, 10, 1), terminos: producto.Terminos));
            await escritura.SaveChangesAsync();
        }

        await using var lectura = Nuevo();
        var cuentas = await lectura.CuentasAhorro.AsNoTracking().ToListAsync();

        Assert.Equal(2, cuentas.Count);
        Assert.All(cuentas, c => Assert.Equal(terminos, c.Terminos));
    }

    [Fact]
    public async Task DosProductosConElMismoNombreCorto_LosImpideElIndiceUnico()
    {
        await using var contexto = Nuevo();
        contexto.ProductosAhorro.Add(ProductoAhorro.Crear("Uno", "UNO", TipoProductoAhorro.Vista, 1m));
        contexto.ProductosAhorro.Add(ProductoAhorro.Crear("Dos", "UNO", TipoProductoAhorro.Vista, 1m));

        await Assert.ThrowsAsync<DbUpdateException>(() => contexto.SaveChangesAsync());
    }
}
