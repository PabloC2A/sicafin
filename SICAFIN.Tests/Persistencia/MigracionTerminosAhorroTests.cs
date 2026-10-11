using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SICAFIN.Domain.Productos;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Persistencia;

/// <summary>
/// Una base con productos, cuentas y tramos de tasa ya registrados sobrevive a la migración que agrega el nombre corto y
/// los términos: cada producto recibe un nombre corto único (en el orden en que se creó), productos y cuentas toman los
/// términos por defecto —que equivalen a lo que hacían hasta ahora— y la tabla de tramos desaparece.
/// </summary>
public sealed class MigracionTerminosAhorroTests
{
    private const string EsquemaAnterior = "20261011020118_AsientoManualPorCuentaYAgenciaDelAsiento";

    private static readonly Guid ProductoA = Guid.Parse("00000000-0000-0000-0000-00000000000A");
    private static readonly Guid ProductoB = Guid.Parse("00000000-0000-0000-0000-00000000000B");
    private static readonly Guid ProductoC = Guid.Parse("00000000-0000-0000-0000-00000000000C");
    private static readonly Guid CuentaA = Guid.CreateVersion7();

    [Fact]
    public async Task ProductosExistentes_RecibenNombreCortoUnicoEnOrdenDeCreacion()
    {
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            await using (var antes = new SicafinDbContext(options))
            {
                await antes.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);
                Assert.DoesNotContain("NombreCorto", await BaseMigrableTemporal.ColumnasAsync(antes, "ProductosAhorro"));
                await InsertarDatosAsync(antes);
            }

            await using var despues = new SicafinDbContext(options);
            await despues.Database.MigrateAsync();

            var productos = await despues.ProductosAhorro.AsNoTracking().ToListAsync();
            var cortos = productos.OrderBy(p => p.CreadoEn).ThenBy(p => p.Id).Select(p => p.NombreCorto).ToList();
            Assert.Equal(["P001", "P002", "P003"], cortos);

            // A y B se crearon en el mismo instante: el desempate es el identificador, no el azar.
            Assert.Equal("P001", productos.Single(p => p.Id == ProductoA).NombreCorto);
            Assert.Equal("P002", productos.Single(p => p.Id == ProductoB).NombreCorto);
            Assert.Equal("P003", productos.Single(p => p.Id == ProductoC).NombreCorto);
            Assert.Empty(await despues.Database.GetPendingMigrationsAsync());
        });
    }

    [Fact]
    public async Task ProductosYCuentasExistentes_TomanLosTerminosPorDefectoYConservanSuSaldoMinimo()
    {
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            await using (var antes = new SicafinDbContext(options))
            {
                await antes.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);
                await InsertarDatosAsync(antes);
            }

            await using var despues = new SicafinDbContext(options);
            await despues.Database.MigrateAsync();

            var productos = await despues.ProductosAhorro.AsNoTracking().ToListAsync();
            Assert.All(productos, p =>
            {
                Assert.Equal(PeriodoCapitalizacion.Mensual, p.Terminos.Capitalizacion);
                Assert.Equal(PeriodoAbono.Mensual, p.Terminos.Abono);
                Assert.Equal(MetodoSaldoInteres.SaldoDiario, p.Terminos.MetodoSaldo);
                Assert.Equal(365, p.Terminos.DiasDelAnio);
                Assert.False(p.Terminos.PermiteSobregiro);
                Assert.Null(p.Terminos.BloqueoFrecuencia);
                Assert.Equal(InactividadAhorro.Ninguna, p.Inactividad);
            });
            Assert.Equal(25m, productos.Single(p => p.Id == ProductoA).SaldoMinimoApertura);
            Assert.Equal(0m, productos.Single(p => p.Id == ProductoB).SaldoMinimoApertura);

            var cuenta = await despues.CuentasAhorro.AsNoTracking().SingleAsync(c => c.Id == CuentaA);
            Assert.Equal(TerminosAhorro.PorDefecto, cuenta.Terminos);
            Assert.Equal(5m, cuenta.TasaPactada);
        });
    }

    [Fact]
    public async Task LosTramosDeTasa_SeRetiranConLaTabla()
    {
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            await using var contexto = new SicafinDbContext(options);
            await contexto.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);
            await InsertarDatosAsync(contexto);
            Assert.Equal(1, await TablasConNombreAsync(contexto, "TramoTasaAhorro"));

            await contexto.Database.MigrateAsync();

            Assert.Equal(0, await TablasConNombreAsync(contexto, "TramoTasaAhorro"));
        });
    }

    [Fact]
    public async Task MigrarHaciaAtras_RecuperaLaTablaDeTramosYQuitaLasColumnasSinPerderLosProductos()
    {
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            await using var contexto = new SicafinDbContext(options);
            await contexto.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);
            await InsertarDatosAsync(contexto);
            await contexto.Database.MigrateAsync();

            await contexto.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);

            Assert.DoesNotContain("NombreCorto", await BaseMigrableTemporal.ColumnasAsync(contexto, "ProductosAhorro"));
            Assert.DoesNotContain("Abono", await BaseMigrableTemporal.ColumnasAsync(contexto, "CuentasAhorro"));
            Assert.Equal(1, await TablasConNombreAsync(contexto, "TramoTasaAhorro"));
            Assert.Equal(3, await contexto.Database.SqlQueryRaw<int>(
                "SELECT COUNT(*) AS Value FROM ProductosAhorro").SingleAsync());

            await contexto.Database.MigrateAsync();
            Assert.Equal(3, await contexto.ProductosAhorro.AsNoTracking().CountAsync());
        });
    }

    private static async Task<int> TablasConNombreAsync(SicafinDbContext contexto, string nombre) =>
        await contexto.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS Value FROM sqlite_master WHERE type = 'table' AND name = {0}", nombre).SingleAsync();

    private static async Task InsertarDatosAsync(SicafinDbContext contexto)
    {
        // A y B comparten el instante de creación; C se creó después.
        await InsertarProductoAsync(contexto, ProductoA, "Vista A", "2026-01-01 00:00:00", "25.00");
        await InsertarProductoAsync(contexto, ProductoB, "Vista B", "2026-01-01 00:00:00", "0");
        await InsertarProductoAsync(contexto, ProductoC, "Vista C", "2026-03-01 08:00:00", "100.00");

        await contexto.Database.ExecuteSqlRawAsync(
            "INSERT INTO TramoTasaAhorro (Id, Desde, Hasta, ProductoAhorroId, Tasa) " +
            "VALUES ({0}, '0', '999.99', {1}, '1.250')",
            Guid.CreateVersion7().ToString().ToUpperInvariant(), ProductoA.ToString().ToUpperInvariant());

        await contexto.Database.ExecuteSqlRawAsync(
            "INSERT INTO CuentasAhorro (Id, ClienteId, CreadoEn, Estado, FechaApertura, FechaUltimoInteres, NumeroCuenta, " +
            "ProductoAhorroId, Saldo, SucursalId, TasaPactada) " +
            "VALUES ({0}, {1}, '2026-01-02 00:00:00', 'Activa', '2026-01-02', '2026-01-02', 'AHO-01-000001', {2}, " +
            "'100.00', {3}, '5.000')",
            CuentaA.ToString().ToUpperInvariant(), Guid.CreateVersion7().ToString().ToUpperInvariant(),
            ProductoA.ToString().ToUpperInvariant(), Guid.CreateVersion7().ToString().ToUpperInvariant());
    }

    private static Task<int> InsertarProductoAsync(
        SicafinDbContext contexto, Guid id, string nombre, string creadoEn, string saldoMinimo) =>
        contexto.Database.ExecuteSqlRawAsync(
            "INSERT INTO ProductosAhorro (Id, Activo, CreadoEn, Nombre, SaldoMinimoApertura, TasaInteresAnual, Tipo) " +
            "VALUES ({0}, 1, {1}, {2}, {3}, '2.500', 'Vista')",
            id.ToString().ToUpperInvariant(), creadoEn, nombre, saldoMinimo);
}
