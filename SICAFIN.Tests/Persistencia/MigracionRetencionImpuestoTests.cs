using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Persistencia;

/// <summary>
/// Hasta la fase 2 toda cuenta retenía con el grupo global RETENCION_RENTA. La migración que pasa la retención al producto
/// y a la cuenta no puede dejar de retener a nadie: cada producto adopta ese grupo y cada cuenta copia el de su producto.
/// </summary>
public sealed class MigracionRetencionImpuestoTests
{
    private const string EsquemaAnterior = "20261009175857_TipoContabilidadProductoAhorro";

    private static readonly Guid Renta = Guid.CreateVersion7();
    private static readonly Guid ProductoA = Guid.CreateVersion7();
    private static readonly Guid ProductoB = Guid.CreateVersion7();
    private static readonly Guid CuentaA = Guid.CreateVersion7();
    private static readonly Guid CuentaB = Guid.CreateVersion7();
    private static readonly Guid CuentaHuerfana = Guid.CreateVersion7();

    [Fact]
    public async Task ProductosYCuentasExistentes_SiguenReteniendoConElGrupoDeRenta()
    {
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            await using (var antes = new SicafinDbContext(options))
            {
                await antes.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);
                Assert.DoesNotContain("RetieneImpuesto", await BaseMigrableTemporal.ColumnasAsync(antes, "ProductosAhorro"));
                Assert.DoesNotContain("RetieneImpuesto", await BaseMigrableTemporal.ColumnasAsync(antes, "CuentasAhorro"));
                await InsertarDatosAsync(antes, conGrupoDeRenta: true);
            }

            await using var despues = new SicafinDbContext(options);
            await despues.Database.MigrateAsync();

            var productos = await despues.ProductosAhorro.AsNoTracking().ToListAsync();
            Assert.Equal(2, productos.Count);
            Assert.All(productos, p =>
            {
                Assert.True(p.RetieneImpuesto, $"el producto {p.Nombre} debe seguir reteniendo");
                Assert.Equal(Renta, p.GrupoImpuestoId);
            });

            var cuentas = await despues.CuentasAhorro.AsNoTracking().ToListAsync();
            Assert.All(cuentas.Where(c => c.Id != CuentaHuerfana), c =>
            {
                Assert.True(c.RetieneImpuesto, $"la cuenta {c.NumeroCuenta} debe seguir reteniendo");
                Assert.Equal(Renta, c.GrupoImpuestoId);
            });

            // Una cuenta cuyo producto no existe no rompe la migración y queda sin retención.
            var huerfana = cuentas.Single(c => c.Id == CuentaHuerfana);
            Assert.False(huerfana.RetieneImpuesto);
            Assert.Null(huerfana.GrupoImpuestoId);
        });
    }

    [Fact]
    public async Task SinElGrupoDeRenta_NadaPasaAReteniendo()
    {
        // Antes, sin el grupo global no se retenía nada; migrar no debe inventar una retención.
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            await using (var antes = new SicafinDbContext(options))
            {
                await antes.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);
                await InsertarDatosAsync(antes, conGrupoDeRenta: false);
            }

            await using var despues = new SicafinDbContext(options);
            await despues.Database.MigrateAsync();

            Assert.All(await despues.ProductosAhorro.AsNoTracking().ToListAsync(), p =>
            {
                Assert.False(p.RetieneImpuesto);
                Assert.Null(p.GrupoImpuestoId);
            });
            Assert.All(await despues.CuentasAhorro.AsNoTracking().ToListAsync(), c =>
            {
                Assert.False(c.RetieneImpuesto);
                Assert.Null(c.GrupoImpuestoId);
            });
        });
    }

    [Fact]
    public async Task MigrarHaciaAtras_QuitaLasColumnasSinPerderDatosYSePuedeRehacer()
    {
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            await using var contexto = new SicafinDbContext(options);
            await contexto.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);
            await InsertarDatosAsync(contexto, conGrupoDeRenta: true);
            await contexto.Database.MigrateAsync();

            await contexto.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);

            Assert.DoesNotContain("RetieneImpuesto", await BaseMigrableTemporal.ColumnasAsync(contexto, "ProductosAhorro"));
            Assert.DoesNotContain("GrupoImpuestoId", await BaseMigrableTemporal.ColumnasAsync(contexto, "CuentasAhorro"));
            Assert.Equal(2, await contexto.Database.SqlQueryRaw<int>(
                "SELECT COUNT(*) AS Value FROM ProductosAhorro").SingleAsync());
            Assert.Equal(3, await contexto.Database.SqlQueryRaw<int>(
                "SELECT COUNT(*) AS Value FROM CuentasAhorro").SingleAsync());

            await contexto.Database.MigrateAsync();
            Assert.All(await contexto.ProductosAhorro.AsNoTracking().ToListAsync(), p => Assert.True(p.RetieneImpuesto));
        });
    }

    private static async Task InsertarDatosAsync(SicafinDbContext contexto, bool conGrupoDeRenta)
    {
        if (conGrupoDeRenta)
            await contexto.Database.ExecuteSqlRawAsync(
                "INSERT INTO GruposImpuestos (Id, Activo, CreadoEn, Nombre) VALUES ({0}, 1, '2026-01-01 00:00:00', 'RETENCION_RENTA')",
                Texto(Renta));

        await InsertarProductoAsync(contexto, ProductoA, "Vista A");
        await InsertarProductoAsync(contexto, ProductoB, "Vista B");
        await InsertarCuentaAsync(contexto, CuentaA, ProductoA, "AHO-01-000001");
        await InsertarCuentaAsync(contexto, CuentaB, ProductoB, "AHO-01-000002");
        await InsertarCuentaAsync(contexto, CuentaHuerfana, Guid.CreateVersion7(), "AHO-01-000003");
    }

    private static Task<int> InsertarProductoAsync(SicafinDbContext contexto, Guid id, string nombre) =>
        contexto.Database.ExecuteSqlRawAsync(
            "INSERT INTO ProductosAhorro (Id, Activo, CreadoEn, Nombre, SaldoMinimoApertura, TasaInteresAnual, Tipo) " +
            "VALUES ({0}, 1, '2026-01-01 00:00:00', {1}, '10.00', '2.500', 'Vista')",
            Texto(id), nombre);

    private static Task<int> InsertarCuentaAsync(SicafinDbContext contexto, Guid id, Guid productoId, string numero) =>
        contexto.Database.ExecuteSqlRawAsync(
            "INSERT INTO CuentasAhorro (Id, ClienteId, CreadoEn, Estado, FechaApertura, FechaUltimoInteres, NumeroCuenta, " +
            "ProductoAhorroId, Saldo, SucursalId, TasaPactada) " +
            "VALUES ({0}, {1}, '2026-01-01 00:00:00', 'Activa', '2026-01-01', '2026-01-01', {2}, {3}, '100.00', {4}, '5.000')",
            Texto(id), Texto(Guid.CreateVersion7()), numero, Texto(productoId), Texto(Guid.CreateVersion7()));

    private static string Texto(Guid id) => id.ToString().ToUpperInvariant();
}
